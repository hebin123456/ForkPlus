# ForkPlus

[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![Build](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml/badge.svg)](https://github.com/hebin123456/ForkPlus/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/hebin123456/ForkPlus)](https://github.com/hebin123456/ForkPlus/releases)
[![Pages](https://img.shields.io/badge/docs-GitHub%20Pages-blue?logo=githubpages&logoColor=white)](https://hebin123456.github.io/ForkPlus/)

ForkPlus는 .NET 10, Avalonia 12, Rust로 개발한 Windows, Linux, macOS용 Git 클라이언트입니다. 한 창에서 커밋 그래프 조회, 파일 비교, 워크트리 관리 및 여러 저장소의 일괄 가져오기가 가능합니다. 같은 창에서 변경 사항을 선택해 스테이징하고 차이점을 검토하며 충돌을 해결하거나 작업을 되돌릴 수 있습니다.

**[다운로드](https://github.com/hebin123456/ForkPlus/releases/latest)** · [릴리스 노트](RELEASE_NOTE.md) · [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest)

> 빌드 환경과 컴파일 단계는 [BUILDING.md](BUILDING.md)를 참조하세요.

[English](README.en.md) | [简体中文](README.md) | [繁體中文](README.zh-Hant.md) | [日本語](README.ja.md) | [한국어](README.ko.md) | [Français](README.fr.md) | [Deutsch](README.de.md) | [Español](README.es.md)

## 주요 기능

- **크로스 플랫폼**: Avalonia 12 기반 크로스 플랫폼 UI 레이어. CI에서 Windows x64 / Windows ARM64 / Linux x64 / Linux ARM64 / macOS arm64 / macOS x64 6개 플랫폼 빌드를 병렬 생성하고, 자체 포함(self-contained) 방식으로 게시(.NET 런타임 설치 불필요)
- **다국어 지원**: 영어, 간체 중국어, 번체 중국어, 일본어, 한국어, 프랑스어, 독일어, 스페인어 8개 언어 내장, JSON 파일로 추가 언어 확장 지원
- **다중 테마 스킨**: 22개 내장 스킨(Light/Dark, Solarized, GitHub, Dracula, Monokai, 빨강/주황/노랑/초록/청록/파랑/보라 7색 각각 라이트·다크 두 가지)과 사용자 정의 색상 덮어쓰기를 즉시 적용
- **[작업 공간 개요](docs/evidence/e2e/workspace-overview/01-workspace.png)** 저장소, 연결된 워크트리 및 Git MM 하위 저장소의 변경 사항, 충돌, 업스트림 차이를 비교할 수 있습니다. 탭을 닫아도 작업 공간에 남습니다.
- **일괄 가져오기** 기능으로 작업 공간 개요에서 선택한 저장소의 원격 정보를 병합 없이 업데이트합니다. 작업을 중지하거나 실패한 항목만 재시도할 수 있습니다.
- **Git MM 동기화** 숨긴 저장소를 포함하여 로컬에서 발견한 저장소를 미리 검사합니다. 동기화가 중단되어도 HEAD, 커밋 및 파일 변경을 확인할 수 있습니다. 강제 동기화는 매번 확인해야 합니다.
- **작업별 변경 관리** 파일을 작업별로 묶고 워크트리마다 커밋 메시지 초안을 저장하세요. 원할 때 AI에 그룹화를 요청할 수 있습니다. 필터를 적용해도 스테이징된 파일은 모두 표시됩니다. 브랜치 메뉴에서 워크트리를 전환할 수 있습니다.
- **Git 2.56+** 병합된 로컬 브랜치와 워크트리별 전용 및 공유 디렉터리를 확인하고, 선택한 파일 중 충돌이 해결된 파일만 스테이징할 수 있습니다.
- **기여 히트맵**: GitHub 스타일 53주 × 7일 커밋 히트맵. 색상 범례와 통계 요약(총 커밋 수 / 최장 연속 커밋 일수 / 가장 활발한 날) 표시, 마우스 호버 시 해당 일의 커밋 수와 Top 3 작성자 표시
- **원격 브랜치 추적**: 우클릭 "추적"을 원격별로 그룹화한 2단계 메뉴로 변경. 메뉴 내 상단 고정 검색 상자로 수많은 원격 브랜치를 빠르게 검색
- AI 코드 기여도와 통계에는 `git-ai`를 사용합니다. 코드 리뷰, 커밋 메시지 생성 및 개발 지원에는 환경 설정에 지정한 모델 서비스를 사용합니다.

## 도구 및 설치

| 도구 | 설치 방식 | 용도 |
| --- | --- | --- |
| Git 2.56.1 | 기본 제공 | 커밋, 가져오기, 풀, 푸시 및 작업 트리 작업을 실행합니다. |
| Git LFS | 내장 Git에 포함 | 대용량 파일을 추적합니다. 시스템 Git을 사용할 때는 `git lfs version`이 실행되는지 확인하세요. |
| [Biturbo](https://github.com/hebin123456/Biturbo) | 기본 제공 | 커밋과 참조를 읽고 커밋 그래프를 캐시하며 트리맵 배치와 일부 Git 하위 프로세스 실행을 담당합니다. |
| [tokei](https://github.com/hebin123456/tokei) | 기본 제공 | 작업 트리, 브랜치 또는 태그의 코드, 주석, 빈 줄을 언어별로 집계합니다. Apple Silicon에서는 이 도구에 Rosetta 2가 필요합니다. |
| [gitflow-avh](https://github.com/petervanderdoes/gitflow-avh) | 별도 설치 | Git Flow 브랜치를 시작하고 완료할 때 `git flow`를 호출합니다. |
| [`git-mm` 3.0+](gitmm/README.ko.md) | 별도 설치 | 매니페스트로 작업 공간을 초기화하고 여러 저장소를 동기화합니다. |
| [`git-ai`](https://github.com/hebin123456/git-ai-release/releases) | 별도 설치 | 커밋과 개별 변경 사항에 대한 AI 기여도와 통계를 표시합니다. |
| [ForkPlus-Plugins](https://github.com/hebin123456/ForkPlus-Plugins/releases/latest) | 별도 설치 | 파일 비교 기능을 확장합니다. 이미지 및 Hex 보기는 기본 제공되며 추가 플러그인은 플랫폼에 맞게 선택하세요. |

### Git 선택 및 자격 증명

모든 배포 패키지에 Git 2.56.1이 포함됩니다. 환경 변수 `forkgitinstance`와 유효한 사용자 지정 경로가 우선합니다. 내장 버전을 사용하려면 설정에서 **ForkPlus Git**을 선택하세요.

**환경설정 → 자격 증명**에서 HTTP(S) 계정을 관리합니다. 필요한 경우 `git.example.com:8443`처럼 포트도 지정하세요. Git MM 초기화 및 동기화는 ForkPlus.AskPass를 사용합니다. 다시 묻도록 설정하면 저장한 비밀번호가 지워지고 사용자 이름은 유지됩니다. 호스트가 없는 응답은 현재 세션에서만 재사용합니다. 저장된 비밀번호가 평문으로 기록되는 `credentials.json` 파일을 보호하세요.

## 프로젝트 구조

```
ForkPlus/
├── src/
│   ├── ForkPlus/              # 메인 애플리케이션 소스(Avalonia 12 크로스 플랫폼 UI), XAML, 에셋
│   │   ├── Biturbo/           # biturbo native 라이브러리의 P/Invoke 바인딩
│   │   ├── Languages/         # 다국어 번역 파일(JSON)
│   │   │   ├── zh-Hans.json   # 간체 중국어
│   │   │   ├── zh-Hant.json   # 번체 중국어
│   │   │   ├── ja-JP.json     # 일본어
│   │   │   ├── ko-KR.json     # 한국어
│   │   │   ├── fr-FR.json     # 프랑스어
│   │   │   ├── de-DE.json     # 독일어
│   │   │   ├── es-ES.json     # 스페인어
│   │   │   └── README.md      # 언어 파일 형식 설명
│   │   └── ...
│   ├── ForkPlus.AskPass/      # Git/SSH 비밀번호 입력 도우미
│   ├── ForkPlus.RI/           # 대화형 rebase 편집기 도우미
│   ├── ForkPlus.AutoUpdater/  # 자동 업데이트 도우미(다운로드, 검증, 설치 디렉터리 교체 후 메인 프로그램 재시작)
│   ├── ForkPlus.Plugins.Abstractions/ # 플러그인 계약(IDiffViewPlugin / IPluginMetadata 등, 호스트와 플러그인 공유)
│   ├── ForkPlus.Plugins.Ui/   # 호스트와 내장 플러그인이 공유하는 비교 뷰 UI 컴포넌트
│   ├── ForkPlus.Plugins.Image/# 내장 이미지 비교 플러그인(plugins/<AssemblyName>/ 디렉터리로 배포)
│   ├── ForkPlus.Plugins.Hex/  # 내장 바이너리 / Hex 비교 플러그인(위와 동일)
│   ├── ForkPlus.Tests/        # xUnit 단위 테스트(Avalonia.Headless UI 스모크 테스트 포함)
│   ├── ForkPlus.AskPass.Tests/# AskPass 도우미 단위 테스트
│   ├── ForkPlus.RI.Tests/     # RI 도우미 단위 테스트
│   ├── ForkPlus.AutoUpdaterTests/ # 자동 업데이트 도우미 단위 테스트
│   └── ForkPlus.Plugins.Tests/# 플러그인 계약과 내장 플러그인 단위 테스트
├── third_party/               # 빌드 시 가져오는 네이티브 바이너리(아래 "biturbo native 라이브러리 출처" 참조)
├── gitmm/                     # git mm 워크플로우 참조 문서
└── .github/workflows/         # GitHub Actions CI 설정
```

## 빌드

### 사전 요구 사항

- Windows 10 이상 / Linux / macOS(크로스 플랫폼 지원)
- .NET 10 SDK
- IDE(선택): Visual Studio 2026(Windows. 저장소 루트의 `OpenForkPlusInVS2026.cmd`로 한 번에 솔루션을 열 수 있습니다), Rider 또는 VS Code
- 별도로 설치한 [Git](https://github.com/hebin123456/git-release/releases)은 2.31 이상이어야 하며 2.40 이상을 권장합니다. Git MM은 별도 설치한 `git-mm` 3.0 이상이 필요하며 환경설정에서 경로를 지정할 수 있습니다.

### 빌드 단계

첫 빌드에는 NuGet 및 GitHub 연결이 필요합니다. 저장소 루트에서 실행하세요.

```bash
dotnet build ForkPlus.sln -c Release
```

배포 시 [desktop/dugite-native](https://github.com/desktop/dugite-native/releases)에서 플랫폼별 Git 압축 파일을 받아 [BundledGit.props](src/ForkPlus/Git/BundledGit.props)의 SHA-256 값과 대조합니다. 일반 `dotnet build`에는 Git이 포함되지 않습니다.

저장소 루트의 `ForkPlus.sln`을 Visual Studio 2026으로 직접 열어 빌드할 수도 있습니다.

### biturbo native 라이브러리 출처

biturbo native(Rust)는 저장소 트리맵 레이아웃, 커밋 그래프 캐시, revision header 파싱 등의 기능을 제공합니다. **이 바이너리는 이 저장소에 커밋되지 않으며**, 빌드 시 [Biturbo 저장소](https://github.com/hebin123456/Biturbo)의 최신 Release에서 자동으로 가져옵니다. 플랫폼별 파일:

| 플랫폼 | 파일 |
|------|------|
| Windows x64 | `third_party/biturbo.dll` |
| Windows ARM64 | `biturbo-arm64.dll` → `third_party/biturbo.dll` |
| Linux x64 | `third_party/libbiturbo.so` |
| Linux arm64 | `third_party/libbiturbo.so`(Biturbo release의 `libbiturbo-arm64.so` 에셋을 다운로드한 뒤 이름 변경) |
| macOS arm64 | `third_party/libbiturbo.dylib` |
| macOS x64 | `libbiturbo-x64.dylib` → `third_party/libbiturbo.dylib` |

구체적인 메커니즘([ForkPlus.csproj](src/ForkPlus/ForkPlus.csproj) 참조):

- `RestoreBiturbo` 타깃(`BeforeTargets=Build`): 현재 플랫폼의 네이티브 라이브러리가 없으면 자동 다운로드(Windows는 PowerShell, Linux/macOS는 bash + curl로 `uname -s`에 따라 `.so` / `.dylib` 선택, Linux는 다시 `uname -m`으로 aarch64 분기, 모두 재시도 포함)
- `CopyHelperExecutables` / `PublishHelperExecutables` 타깃(`AfterTargets=Build` / `Publish`): 네이티브 라이브러리와 AskPass/RI 하위 프로세스 산출물을 Build / Publish 출력 디렉터리로 복사
- `.gitignore`가 `third_party/`의 이 파일들을 이미 제외함

따라서 첫 빌드에는 GitHub 네트워크 접근이 필요합니다. CI에서는 workflow가 명시적으로 다운로드하고 검증하며(비어 있지 않고 1MB 초과) csproj의 `RestoreBiturbo`가 대체 수단으로 작동합니다.

### tokei 출처

[tokei](https://github.com/XAMPPRocky/tokei)(MIT 라이선스)는 통계 패널의 "코드 라인 수" 기능에 사용됩니다. 빌드 시 [hebin123456/tokei](https://github.com/hebin123456/tokei) 저장소의 최신 Release에서 **사전 컴파일된 바이너리**를 가져오므로 로컬 Rust 툴체인이 필요 없습니다:

- Windows x64 / ARM64 → 단일 exe, `third_party/tokei.exe`로 저장
- Linux x64 / Linux arm64 / macOS → tar.gz(단일 `tokei` 바이너리 포함), 압축 해제 후 `third_party/tokei`로 저장
- Linux arm64는 `tokei-aarch64-unknown-linux-gnu.tar.gz` 에셋 사용. macOS 에셋은 x86_64이며 Apple Silicon에서는 Rosetta 2를 통해 실행

메커니즘은 biturbo와 동일: `RestoreTokei` 타깃(`BeforeTargets=Build`)이 자동으로 가져오고, CI가 명시적으로 다운로드·검증하며, `.gitignore`가 산출물을 제외합니다.

### OxyPlot.Avalonia 출처

차트 라이브러리 [OxyPlot.Avalonia](https://github.com/oxyplot/oxyplot-avalonia)(MIT 라이선스)는 통계 패널의 플롯 컨트롤에 사용됩니다. **공식 저장소는 Avalonia 11에 머물러 있고 바이너리를 게시하지 않으므로**, 이 저장소는 [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) 포크가 게시하는 **사전 빌드된 NuGet 패키지**를 사용합니다(Avalonia 12.1.1 기준 네이티브 컴파일, net8.0 / net10.0 듀얼 타깃):

- 패키지 버전에는 `-avalonia12.x` 시험판 접미사가 붙어(예: `2.1.2-avalonia12.1`) nuget.org 공식 `2.1.2`(Avalonia 11 대상)와 절대 혼동되지 않으며, 복원은 항상 포크 패키지만 찾습니다
- 빌드 시 포크 저장소의 최신 Release에서 `OxyPlot.Avalonia.<버전>.nupkg`를 `third_party/nuget/`로 다운로드하여(저장소 루트의 `nuget.config`에 등록된 로컬 디렉터리 소스) `PackageReference`로 복원됩니다
- 가져오기 메커니즘: ForkPlus.csproj의 `RestoreOxyPlotAvalonia` 타깃(`BeforeTargets=Restore;Build`, 로컬 개발용) + CI 명시적 다운로드 단계(build.yml, macOS 러너에서의 MSBuild Exec 차이 회피), `.gitignore`가 산출물을 제외합니다
- 업그레이드 = 포크 저장소에서 `AvaloniaVersion`을 변경한 뒤 `v*` 태그로 새 Release를 게시하고, 이 저장소는 `ForkPlus.csproj`의 `OxyPlotAvaloniaPackageVersion` 한 곳만 바꾸면 됩니다

### 지속적 통합

[GitHub Actions](.github/workflows/build.yml) · 기본 워크플로는 6개 대상 빌드와 Linux 테스트를 실행합니다. `v*` 태그를 푸시하고 빌드와 테스트가 통과하면 릴리스를 게시합니다. 수동 실행에서는 테스트만 선택할 수 있습니다.

| 매트릭스 | Runner | RID |
|------|--------|-----|
| windows-x64 | windows-latest | win-x64 |
| windows-arm64 | windows-11-arm(네이티브 ARM64 러너, 공개 저장소 무료) | win-arm64 |
| linux-x64 | ubuntu-latest | linux-x64 |
| linux-arm64 | ubuntu-22.04-arm(네이티브 ARM64 러너, 공개 저장소 무료) | linux-arm64 |
| macos-arm64 | macos-latest | osx-arm64 |
| macos-x64 | macos-latest(Apple Silicon에서 크로스 publish) | osx-x64 |

배포 패키지에는 .NET 10 런타임, Git, AskPass, RI, 업데이트 도구, Biturbo, tokei, 언어 파일, 이미지 및 Hex 플러그인이 포함됩니다. [Releases](https://github.com/hebin123456/ForkPlus/releases) · [Actions](https://github.com/hebin123456/ForkPlus/actions)

## 테스트

- 단위 테스트: `dotnet test src/ForkPlus.Tests/ForkPlus.Tests.csproj`(크로스 플랫폼 Avalonia.Headless UI 스모크·E2E 테스트 포함, 단위 테스트와 함께 실행)
- CI는 태그 빌드와 수동 트리거 시 ubuntu 러너에서 전체 스위트(AskPass / RI 도우미 테스트 포함)를 실행합니다. gitflow-avh와 git-lfs에 의존합니다(workflow 주석 참조)

## 다국어 지원

### 내장 언어

| 언어 코드 | 표시 이름 | 상태 |
|-----------|-----------|------|
| `en` | English | 소스 언어 |
| `zh-Hans` | 简体中文 | 완전 |
| `zh-Hant` | 繁體中文 | 완전 |
| `ja-JP` | 日本語 | 완전 |
| `ko-KR` | 한국어 | 완전 |
| `fr-FR` | Français | 완전 |
| `de-DE` | Deutsch | 완전 |
| `es-ES` | Español | 완전 |

### 새 언어 추가

`src/ForkPlus/Languages/` 디렉터리에 새 `<언어-코드>.json` 파일을 생성하면 됩니다. 코드 변경이 필요 없습니다. 파일 형식:

```json
{
  "code": "ko",
  "name": "한국어",
  "translations": {
    "Preferences": "환경설정",
    "General": "일반",
    "Commit": "커밋"
  }
}
```

자세한 내용은 [src/ForkPlus/Languages/README.md](src/ForkPlus/Languages/README.md)를 참조하세요.

### 국제화 API

코드베이스는 다음 API를 사용하여 국제화를 구현합니다:

- `PreferencesLocalization.Current("English text")` — 단순 문자열 번역
- `PreferencesLocalization.FormatCurrent("...{0}...", args)` — 매개변수가 있는 문자열 번역
- `PreferencesLocalization.Translate(text, language)` — 특정 언어에 대한 번역

## 다운로드

- CI 빌드 산출물(태그 없는 수동 실행): [Actions](https://github.com/hebin123456/ForkPlus/actions) 페이지 → 해당 build 실행 → Artifacts(자체 포함 방식, .NET 10 런타임 동봉, 설치 불필요)
- 정식 릴리스: [Releases 페이지](https://github.com/hebin123456/ForkPlus/releases)(자체 포함 방식, .NET 10 런타임 동봉, 설치 불필요, 6개 플랫폼 zip)
- 각 버전의 변경 사항은 [Release Notes](RELEASE_NOTE.md)를 참조하세요(원본 WPF 버전의 역사 포함)

## 개발 규칙

- 애플리케이션 자체를 수정할 때는 `src/ForkPlus` 디렉터리 내에 머무르세요. `third_party/`의 런타임 바이너리(biturbo native 라이브러리, tokei)는 빌드 시 자동으로 가져오므로 바이너리를 수동으로 커밋하지 마세요
- 빌드에서는 `third_party/`의 기존 파일을 재사용합니다. Biturbo 또는 tokei를 업데이트하려면 대상 바이너리를 다른 곳으로 옮긴 뒤 다시 빌드하세요.
- 차트 라이브러리 OxyPlot.Avalonia는 [hebin123456/oxyplot-avalonia](https://github.com/hebin123456/oxyplot-avalonia) fork의 사전 컴파일된 nupkg를 소비합니다(Avalonia 12.1.1 기준으로 컴파일; 공식 패키지는 Avalonia 11에 머물러 있으며 그 XAML IL은 12 런타임에서 MissingMethodException을 발생시킵니다). 빌드 시 해당 fork의 latest Release에서 가져옵니다

## 라이선스

이 프로젝트는 [MIT License](LICENSE)로 오픈소스입니다.

Copyright (c) 2026 hebin123456
