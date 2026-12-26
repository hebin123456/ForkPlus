"""Generate a historical change index from a full checkout. No network access."""
from collections import Counter, defaultdict
import re
import subprocess
import sys

base = sys.argv[1] if len(sys.argv) > 1 else 'v6.0.1'
repo = 'https://github.com/hebin123456/ForkPlus'
fix = re.compile(r'\b(?:fix(?:es|ed)?|hotfix|repair|revert)\b|修复|解决|回归|修正|纠正|修补|补漏|补丁|绕过|防止|崩溃|卡死|闪退', re.I)
chapter = re.compile(r'^## (v[0-9.]+)\s*$', re.M)


def git(*args):
    return subprocess.check_output(['git', *args]).decode('utf-8', 'replace')


def blobs(specs):
    # Read text files only, including both historical spellings for release notes.
    result = {}
    with subprocess.Popen(['git', 'cat-file', '--batch'], stdin=subprocess.PIPE, stdout=subprocess.PIPE) as batch:
        for spec in specs:
            batch.stdin.write((spec + '\n').encode())
            batch.stdin.flush()
            header = batch.stdout.readline().split()
            if header[-1] == b'missing':
                continue
            data = batch.stdout.read(int(header[-1]))
            if batch.stdout.read(1) != b'\n':
                raise RuntimeError('Unexpected cat-file response')
            result[spec] = data.decode('utf-8-sig', 'replace')
        batch.stdin.close()
    return result


def run():
    if git('rev-parse', '--is-shallow-repository').strip() == 'true':
        raise SystemExit('A full clone is required')
    rev = git('rev-parse', '--verify', base + '^{commit}').strip()
    tags = git('tag', '--merged', rev, '--sort=version:refname').splitlines()
    tags = [tag for tag in tags if re.fullmatch(r'v?\d+\.\d+\.\d+', tag)]
    notes = ['RELEASE_NOTE.md', 'RELEASENOTES.md']
    assembly = 'src/ForkPlus/Properties/AssemblyInfo.cs'
    data = blobs(f'{tag}:{name}' for tag in tags for name in [assembly, *notes])
    current = set(chapter.findall(git('show', rev + ':RELEASE_NOTE.md')))
    by_sha = defaultdict(list)
    refs = git('for-each-ref', '--format=%(refname:short) %(objectname) %(*objectname)', 'refs/tags')
    for line in refs.splitlines():
        parts = line.split()
        if parts[0] in tags:
            by_sha[parts[-1]].append(parts[0])
    counts = Counter()
    releases = []
    for tag in tags:
        app = data.get(tag + ':' + assembly, '')
        version = re.search(r'^\[assembly: AssemblyInformationalVersion\("([^"]+)"\)', app, re.M)
        value = version[1] if version else '未读取'
        if value == tag.lstrip('v'):
            counts['版本一致'] += 1
        key = 'v' + tag.lstrip('v')
        original = '未找到'
        for name in notes:
            if key in chapter.findall(data.get(tag + ':' + name, '')):
                original = f'[原文]({repo}/blob/{tag}/{name}#{key.replace(".", "")})'
                counts['标签内有同名章节'] += 1
                break
        now = '有' if key in current else '无'
        releases.append(f'| [{tag}]({repo}/tree/{tag}) | {value} | {original} | {now} |')

    history = git('-c', 'core.quotePath=false', 'log', '--date=short', '--no-renames',
                  '--diff-merges=first-parent', '--format=%x1e%H%x1f%ad%x1f%s', '--name-only', rev)
    commits = []
    for record in history.split('\x1e')[1:]:
        header, *paths = record.strip().split('\n')
        sha, date, subject = header.split('\x1f', 2)
        files = [p for p in paths if p.startswith('src/') and p.endswith(('.cs', '.xaml', '.axaml'))]
        test = any('.Tests/' in p and p.endswith('.cs') and 'CoverageManifest' not in p for p in files)
        prod = [p for p in files if '.Tests/' not in p and p != assembly]
        hit = fix.search(subject) is not None
        if hit:
            counts['修复候选'] += 1
            if prod:
                counts['涉及产品代码'] += 1
                counts['同时改测试源码' if test else '未同时改测试源码'] += 1
        subject = subject.replace('|', r'\|').replace('<', '&lt;').replace('>', '&gt;')
        labels = ', '.join(by_sha.get(sha, []))
        commits.append(f'| [{sha[:7]}]({repo}/commit/{sha}) | {date} | {labels} | {"是" if hit else ""} | {len(prod)} | {"有" if test else ""} | {subject} |')

    assert len(commits) == int(git('rev-list', '--count', rev))
    print(f'# ForkPlus 历史核对索引 · {base}\n')
    print(f'基线 [{rev[:7]}]({repo}/tree/{rev})，共 {len(commits)} 个提交、{len(tags)} 个版本标签、{len(current)} 个发布说明章节。')
    print('只对照 Git 中的源码和说明。旧标签显示的是当时声明的版本，未解包历史安装包。\n')
    print(' | '.join(f'{key} {n}' for key, n in counts.items()))
    print('\n## 版本记录\n')
    print('旧版同时检查 RELEASE_NOTE.md 与 RELEASENOTES.md。未找到同名章节的版本可能与其他版本合并记录。\n')
    print('| 标签 | AssemblyInformationalVersion | 标签内同名章节 | 基线内同名章节 |\n|---|---|---|---|')
    print(*releases, sep='\n')
    print('\n## 提交记录\n')
    print('候选由提交标题中的修复相关词筛出，包含补丁功能等误报，也可能漏掉无描述的修复。产品文件数统计 src 目录的 C#、XAML 和 AXAML，排除测试及主版本声明。测试列只表示同提交改动了测试项目的 C# 文件，排除覆盖清单。空白不能证明没有测试，标记也不能证明行为正确。\n')
    print('| 提交 | 日期 | 标签 | 修复候选 | 产品文件 | 测试 | 标题 |\n|---|---|---|---|---:|---|---|')
    print(*commits, sep='\n')


if __name__ == '__main__':
    run()
