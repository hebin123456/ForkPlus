(() => {
  const { version, chapters } = window.manual;
  const $ = selector => document.querySelector(selector);
  const groups = ['全部', '快速入门', '提交与历史', '分支协作', '进阶工具', '配置与扩展'];
  const repo = 'https://github.com/hebin123456/ForkPlus';
  const home = $('.home');
  const changes = $('.changes');
  const page = chapters.findIndex(ch => location.pathname.endsWith('/' + ch.url));
  const icon = path => `<svg viewBox="0 0 24 24" width="21" height="21" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="${path}"/></svg>`;
  const magnifier = icon('M18 10a7 7 0 1 1-14 0 7 7 0 0 1 14 0ZM16 15l5 6');
  const shortcut = /Mac/.test(navigator.platform) ? '⌘ K' : 'Ctrl K';
  const theme = document.documentElement;
  try { theme.dataset.mode = localStorage.manualTheme || ''; } catch {}
  const bar = document.createElement('header');
  bar.className = 'bar';
  bar.innerHTML = `<nav class="wrap">
    <a class="brand" href="index.html"><img width="32" height="32" alt="" src="assets/logo.png">ForkPlus</a>
    <a class="version" href="changes.html">${version}</a>
    ${home ? '' : '<button class="search">' + magnifier + '<span>搜索手册</span><kbd>' + shortcut + '</kbd></button>'}
    <a class="manual-link" ${changes ? '' : 'aria-current="page"'} href="index.html">使用手册</a>
    <a ${changes ? 'aria-current="page"' : ''} href="changes.html">更新日志</a>
    <a class="github" href="${repo}">GitHub ↗</a>
    <button class="theme" aria-label="切换深浅主题" title="切换深浅主题"></button>
    <a class="download" href="${repo}/releases/latest">${icon('M12 3v12m-5-5 5 5 5-5M4 15v5h16v-5')}下载</a>
  </nav>`;
  document.body.prepend(bar);
  function updateTheme() {
    const dark = theme.dataset.mode === 'dark' || (!theme.dataset.mode && matchMedia('(prefers-color-scheme: dark)').matches);
    $('.theme').innerHTML = icon(dark
      ? 'M17 12a5 5 0 1 1-10 0 5 5 0 0 1 10 0ZM12 2v2m0 16v2M2 12h2m16 0h2M5 5l1 1m12 12 1 1M5 19l1-1M18 6l1-1'
      : 'M20 15A9 9 0 0 1 9 4a9 9 0 1 0 11 11Z');
    $('.theme').onclick = () => {
      theme.dataset.mode = dark ? 'light' : 'dark';
      try { localStorage.manualTheme = theme.dataset.mode; } catch {}
      updateTheme();
    };
  }
  updateTheme();
  matchMedia('(prefers-color-scheme: dark)').addEventListener('change', updateTheme);

  if (home) {
    const icons = [
      'M2 19V5h8l2 3h10v3H6L2 19h18l2-8',
      'M3 4h18v16H3zM3 9h18M9 9v11',
      'M5 2v3M5 9v6m0 4v3M7 7a2 2 0 1 1-4 0 2 2 0 1 1 4 0Zm0 10a2 2 0 1 1-4 0 2 2 0 1 1 4 0ZM7 17q9 0 9-8m2-2a2 2 0 1 1-4 0 2 2 0 1 1 4 0Z',
      'M5 3h10l4 4v5M5 3v18h6M9 8h3m-3 4h2m8 4a3 3 0 1 1-6 0 3 3 0 1 1 6 0Zm-1 2 3 3',
      'M2 12h5m10 0h5M17 12a5 5 0 1 1-10 0 5 5 0 1 1 10 0Z',
      'M3 4h18v16H3zM12 4v16M6 12h3m6 0h3m-1.5-1.5v3',
      'M3 4h18v16H3zM3 17l5-5 5 5 3-3 5 5M16 9a1 1 0 1 1-2 0 1 1 0 1 1 2 0',
      'M2 6h20v13H2zM6 10h.1m4 0h.1m4 0h.1m4 0h.1M8 15h8',
      'M6 3v13m3 3a3 3 0 1 1-6 0 3 3 0 1 1 6 0ZM6 15q12 0 12-8m3-3a3 3 0 1 1-6 0 3 3 0 1 1 6 0Z',
      'M3 3h9l10 10-9 9L3 12zM9 8a1 1 0 1 1-2 0 1 1 0 1 1 2 0Z',
      'M3 4v6h6M3 10a9 9 0 1 1 2 8M12 7v6l4 2',
      'M3 4h18v4H3zM5 8v12h14V8M10 12h4',
      'M7 18H6a5 5 0 0 1-1-10 7 7 0 0 1 13 1 5 5 0 0 1 0 9h-1M12 21V10m-4 4 4-4 4 4',
      'M4 20v-5L17 2m-5 0h5v5M4 3v2l3 3m6 6 5 5h3',
      'M8 3h8v6H8zM2 15h8v6H2zm12 0h8v6h-8zM12 9v3m-6 3v-3h12v3',
      'M5 3h10l4 4v14H5zM9 12h6m-3-3v6',
      'M3 4h6v6H3zm12 10h6v6h-6zM9 7h9v7M6 10v7h9',
      'M3 4h7v7H3zm11 0h7v7h-7zM3 15h7v6H3zm11 0h7v6h-7z',
      'M3 7l9-5 9 5v10l-9 5-9-5zM3 7l9 5 9-5m-9 5v10',
      'M2 12q10-16 20 0-10 16-20 0ZM15 12a3 3 0 1 1-6 0 3 3 0 1 1 6 0Z',
      'M3 7h4m4 0h10M3 17h10m4 0h4M7 4h4v6H7zm6 10h4v6h-4z',
      'M4 3h16v18H4zM8 8h8M8 12h8M8 16h3',
      'M12 12a5 5 0 1 0-1-1L3 19v2h4v-3h3z',
      'M10 4q0 9 8 9-8 0-8 9 0-9-8-9 8 0 8-9ZM19 2v6m-3-3h6',
      'M3 4h18v13H9l-6 4zM7 10h.1m5 0h.1m5 0h.1',
      'M8 3v6m8-6v6M5 9h14v2a7 7 0 0 1-14 0zM12 18v4'
    ];
    $('.search').insertAdjacentHTML('afterbegin', magnifier);
    $('.search kbd').textContent = shortcut;
    const cards = document.querySelectorAll('.chapter-card');
    cards.forEach((card, i) => card.insertAdjacentHTML('afterbegin', '<i>' + icon(icons[i]) + '</i>'));
    const filters = $('.directory nav');
    groups.forEach((group, i) => {
      const button = document.createElement('button');
      button.textContent = group;
      button.setAttribute('aria-pressed', i === 0);
      button.onclick = () => {
        for (const item of filters.children) item.setAttribute('aria-pressed', item === button);
        cards.forEach(card => card.hidden = i !== 0 && +card.dataset.group !== i);
      };
      filters.append(button);
    });
  } else {
    $('.manual-nav')?.remove();
    const article = $('.manual-main');
    const layout = document.createElement('div');
    layout.className = 'layout';
    article.before(layout);
    const side = document.createElement('aside');
    const toc = document.createElement('aside');
    layout.append(side, article, toc);
    side.className = 'sidebar';
    toc.className = 'toc';
    const link = (ch, prefix = '') => `<a href="${ch.url}" ${chapters[page] === ch ? 'aria-current="page"' : ''}>${prefix}${ch.title}</a>`;
    side.innerHTML = groups.slice(1).map((group, i) =>
      '<strong>' + group + '</strong>' + chapters.filter(ch => ch.group === i+1).map(ch => link(ch)).join('')).join('');
    if (page >= 0) {
      $('.manual-header').remove();
      const ch = chapters[page];
      article.insertAdjacentHTML('afterbegin', `<div class="crumb"><a href="index.html">手册</a> / ${groups[ch.group]} / 第 ${page + 1} 章</div><h1>${ch.title}</h1>`);
      article.insertAdjacentHTML('beforeend', `<nav class="pager">${page ? link(chapters[page-1], '← ') : ''}${chapters[page+1] ? link(chapters[page+1], '下一章 · ') : ''}</nav>`);
      article.querySelectorAll('h2,h3').forEach((h, i) => h.id ||= ch.sections[i][1]);
      const current = side.querySelector('[aria-current]');
      side.scrollTop = current.offsetTop - side.clientHeight / 2;
    }
    const headings = [...article.querySelectorAll('h2')];
    toc.innerHTML = '<strong>本页目录</strong>';
    const links = headings.map(h => {
      const a = document.createElement('a');
      a.href = '#' + h.id;
      a.textContent = h.textContent;
      toc.append(a);
      return a;
    });
    const track = () => {
      const i = headings.filter(h => h.getBoundingClientRect().top < 130).length - 1;
      links.forEach((a, j) => a.classList.toggle('current', i === j));
    };
    addEventListener('scroll', track, {passive:true});
    track();
    article.querySelectorAll('table').forEach(table => {
      const wrap = document.createElement('div');
      wrap.className = 'scroll';
      table.before(wrap);
      wrap.append(table);
    });
    const zoom = document.createElement('dialog');
    zoom.className = 'zoom';
    document.body.append(zoom);
    zoom.onclick = () => zoom.close();
    article.querySelectorAll('img').forEach(img => {
      img.tabIndex = 0;
      img.setAttribute('role','button');
      img.onclick = () => {
        const copy = new Image();
        copy.src = img.src;
        copy.alt = img.alt;
        zoom.replaceChildren(copy);
        zoom.showModal();
      };
      img.onkeydown = event => { if (event.key === 'Enter') img.click(); };
    });
    if (location.hash) document.getElementById(location.hash.slice(1))?.scrollIntoView();
  }

  const dialog = document.createElement('dialog');
  dialog.className = 'finder';
  dialog.setAttribute('aria-label', '搜索手册');
  dialog.innerHTML = `<form method="dialog">${magnifier}<input type="search" placeholder="搜索章节、命令或快捷键" aria-label="搜索手册" autocomplete="off"><button>关闭</button></form><div class="hits"></div>`;
  document.body.append(dialog);
  const input = dialog.querySelector('input');
  const hits = $('.hits');
  let selected;
  const select = i => {
    hits.children[selected]?.classList.remove('chosen');
    selected = i;
    hits.children[i]?.classList.add('chosen');
    hits.children[i]?.scrollIntoView({block: 'nearest'});
  };
  function search() {
    const terms = input.value.trim().toLowerCase().split(/\s+/);
    const matches = [];
    for (const ch of chapters) {
      for (const [label, id, text] of terms[0] ? ch.sections : [['', '', '']]) {
        const fields = [label, ch.title, text].map(field => field.toLowerCase());
        const scores = terms.map(term => fields.findIndex(field => field.includes(term)));
        if (!scores.includes(-1)) matches.push({ch, label, id, score:scores.reduce((a,b) => a+[0,1,4][b],0)});
      }
    }
    hits.replaceChildren();
    for (const {ch, label, id} of matches.sort((a,b) => a.score - b.score)) {
      const a = document.createElement('a');
      a.href = ch.url + (id ? '#' + id : '');
      a.textContent = label ? ch.title + '  ›  ' + label : ch.title;
      a.onclick = () => dialog.close();
      hits.append(a);
    }
    if (!matches.length) hits.textContent = '未找到相关内容，试试更短的关键词。';
    select(0);
  }
  input.oninput = search;
  input.onkeydown = e => {
    if (e.isComposing) return;
    if (e.key === 'Escape') { e.preventDefault(); dialog.close(); return; }
    if (['ArrowDown','ArrowUp','Enter'].includes(e.key)) {
      e.preventDefault();
      if (e.key === 'Enter') hits.children[selected]?.click();
      else if (hits.children.length) select((selected + (e.key === 'ArrowDown' ? 1 : -1) + hits.children.length) % hits.children.length);
    }
  };
  $('.search').onclick = () => { dialog.showModal(); search(); input.select(); };
  dialog.onclick = e => { if (e.target === dialog) dialog.close(); };
  document.addEventListener('keydown', e => {
    if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 'k') {
      e.preventDefault();
      if (!$('dialog[open]')) $('.search').click();
    }
  });
})();
