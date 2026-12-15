(function () {
  'use strict';

  const RING_C = 2 * Math.PI * 28;
  const GOAL_DG = 10000;

  // ------------------------------------------------------------------ formatting

  function formatInt(value) {
    return String(Math.round(value)).replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
  }

  function formatGrams(dg) {
    const whole = Math.floor(dg / 10);
    const frac = dg % 10;
    return formatInt(whole) + ',' + frac;
  }

  function formatPercent(dg) {
    const pct = Math.max(0, Math.min(100, (dg / GOAL_DG) * 100));
    if (pct >= 99.9) return (pct).toFixed(2).replace('.', ',') + ' %';
    return Math.round(pct) + ' %';
  }

  function img(tint, name) {
    return '<img src="icons/' + tint + '/' + name + '.png" alt="">';
  }

  const LOCK_SVG = '<svg class="lock-ico" viewBox="0 0 48 48"><use href="#icon-lock"/></svg>';

  // ------------------------------------------------------------------ HUD data

  function row(segments) { return segments; }
  function key(k, text) { return { key: k, text: text }; }
  function sep(t) { return { sep: t || '·' }; }
  function text(t) { return { text: t }; }
  function prefix(t) { return { prefix: t }; }

  const SLUICE_CARD_WASHING = {
    kind: 'sluice',
    titleMain: 'ЖЕЛОБ',
    titleRest: '· загрузки 3/5',
    status: 'Промывается 2,4 г · осталось 6 с',
    progress: 0.52,
    rows: [row([key('E', 'Забрать концентрат · 11,8 г')])]
  };

  const HUD_STATES = {
    hud: {
      label: 'HUD · старт',
      goal: { num: 'Цель 1/7', name: 'Первые крупинки', pct: 0.6, text: '3 / 5 самородков' },
      totalDg: 124, coins: 124, level: 'Ур. 1', xp: 12, xpMax: 50, tool: 1,
      ring: null, washLabel: false, hint: null,
      toasts: [{ text: '+2,1 г', kind: 'gold' }, { text: 'Самородок +4 г' }, { text: '+20 XP', kind: 'xp' }],
      context: 'WASD — идти · ЛКМ — подобрать самородок'
    },
    'hud-wash': {
      label: 'HUD · промывка лотком',
      goal: { num: 'Цель 2/7', name: 'Промыть по-настоящему', pct: 0.5, text: '25 / 50 г лотком' },
      totalDg: 284, coins: 284, level: 'Ур. 2', xp: 60, xpMax: 150, tool: 2,
      ring: 0.42, washLabel: true, hint: null,
      toasts: [{ text: '+2,1 г', kind: 'gold' }, { text: '+30 XP', kind: 'xp' }],
      context: 'Удерживайте ЛКМ, чтобы промыть породу'
    },
    'hud-sluice': {
      label: 'HUD · карточка желоба',
      goal: { num: 'Цель 3/7', name: 'Свой желоб', pct: 2 / 3, text: '2 / 3 загрузки' },
      totalDg: 1284, coins: 1280, level: 'Ур. 3', xp: 260, xpMax: 350, tool: 3,
      ring: null, washLabel: false, hint: SLUICE_CARD_WASHING,
      toasts: [{ text: 'Самородок +4 г' }, { text: '+20 XP', kind: 'xp' }],
      context: 'Улучшения — в TAB'
    },
    'hud-full': {
      label: 'HUD · желоб полон',
      goal: { num: 'Цель 4/7', name: 'Первое улучшение', pct: 0, text: 'Купите любое улучшение (TAB)' },
      totalDg: 2368, coins: 2368, level: 'Ур. 4', xp: 360, xpMax: 700, tool: 3, levelUp: true,
      ring: null, washLabel: false,
      hint: { kind: 'sluice', titleMain: 'ЖЕЛОБ ПОЛОН', titleRest: '· 5/5', status: null, progress: null, rows: [row([key('E', 'Забрать концентрат · 19,6 г')])] },
      toasts: [{ text: 'Новый уровень!', kind: 'level' }, { text: 'Цель выполнена', kind: 'goal' }],
      context: 'K — навыки', contextAccent: true
    },
    'hud-build': {
      label: 'HUD · стройка',
      goal: { num: 'Цель 3/7', name: 'Свой желоб', pct: 2 / 3, text: '2 / 3 загрузки' },
      totalDg: 1284, coins: 1280, level: 'Ур. 3', xp: 260, xpMax: 350, tool: 3,
      ring: null, washLabel: false,
      hint: { kind: 'simple', status: 'Режим строительства', rows: [row([key('ЛКМ', 'поставить'), sep('·'), key('ПКМ', 'Отмена')])] },
      toasts: [],
      context: 'ЛКМ — поставить · ПКМ — отмена'
    },
    'hud-remove': {
      label: 'HUD · удаление',
      goal: { num: 'Цель 3/7', name: 'Свой желоб', pct: 2 / 3, text: '2 / 3 загрузки' },
      totalDg: 1284, coins: 1280, level: 'Ур. 3', xp: 260, xpMax: 350, tool: 3,
      ring: null, washLabel: false,
      hint: { kind: 'simple', status: 'Убрать желоб', rows: [row([key('ЛКМ', 'Убрать'), sep('·'), key('ПКМ', 'Отмена')])] },
      toasts: [],
      context: 'Убрать можно только пустой желоб'
    },
    'hud-warn': {
      label: 'HUD · отказ',
      goal: { num: 'Цель 3/7', name: 'Свой желоб', pct: 2 / 3, text: '2 / 3 загрузки' },
      totalDg: 1284, coins: 1280, level: 'Ур. 3', xp: 260, xpMax: 350, tool: 3,
      ring: null, washLabel: false,
      hint: { kind: 'warning', text: 'Сначала заберите концентрат (E)' },
      toasts: [], context: ''
    },
    'hud-done': {
      label: 'HUD · пройдено',
      goal: { num: 'Цель 7/7', name: 'Тонна? Пока килограмм', pct: 1, text: 'Верховье пройдено', done: true },
      totalDg: 10000, coins: 2130, level: 'Ур. 6', xp: 1100, xpMax: 1100, levelMax: true, tool: 1,
      ring: null, washLabel: false, hint: null, toasts: [],
      context: 'Верховье пройдено · можно дособирать золото и улучшения'
    }
  };

  const SLOTS = [
    { n: 1, label: 'Руки', icon: 'icon-hand' },
    { n: 2, label: 'Лоток', icon: 'icon-pan' },
    { n: 3, label: 'Лопата', icon: 'icon-shovel' },
    { n: 4, label: 'Эжектор', locked: true },
    { n: 5, label: 'Гидромонитор', locked: true },
    { n: 6, label: 'Гидрофреза', locked: true },
    { n: 7, label: 'Драга', locked: true }
  ];

  // ------------------------------------------------------------------ Tab data

  const TAB_STATES = {
    'tab-tools': { label: 'Tab · Инструменты', tab: 'tools' },
    'tab-mech': { label: 'Tab · Механизация', tab: 'mech' },
    'tab-wash': { label: 'Tab · Промывка', tab: 'wash' }
  };

  const TAB_NAMES = [
    { id: 'tools', label: 'Инструменты' },
    { id: 'mech', label: 'Механизация' },
    { id: 'wash', label: 'Промывка' }
  ];

  const TAB_COINS = 420;

  const UPGRADES = {
    tools: [
      {
        name: 'Руки', tabName: 'Инструменты', icon: 'gold-nuggets', level: 2, max: 5, price: 231,
        effect: '<b>Сейчас:</b> +20 % к радиусу и +16 % к скорости подбора самородков и рыбки',
        next: 'Следующий уровень: +30 % к радиусу, +24 % к скорости'
      },
      {
        name: 'Лоток', tabName: 'Инструменты', icon: 'empty-wood-bucket', level: 3, max: 5, price: 590,
        effect: '<b>Сейчас:</b> +24 % к скорости промывки, +3 % к извлечению',
        next: 'Следующий уровень: +32 % к скорости, +4 % к извлечению'
      },
      {
        name: 'Лопата', tabName: 'Инструменты', icon: 'trench-spade', level: 0, max: 5, price: 140,
        effect: '<b>Сейчас:</b> базовый копок 1,2 с, золото за загрузку без бонуса',
        next: 'Следующий уровень: +8 % к скорости копания, +6 % к золоту за загрузку'
      }
    ],
    mech: [
      {
        name: 'Желоб', tabName: 'Механизация', icon: 'gold-mine', level: 2, max: 5, price: 520,
        effect: '<b>Сейчас:</b> +12 % к скорости промывки, ёмкость 6 загрузок',
        next: 'Следующий уровень: +18 % к скорости промывки и +1 загрузка (до 7)'
      }
    ],
    wash: [
      {
        name: 'Уловитель', tabName: 'Промывка', icon: 'gold-stack', level: 1, max: 5, price: 272,
        effect: '<b>Сейчас:</b> +1 % к извлечению лотка, +1,5 % к извлечению желоба',
        next: 'Следующий уровень: +2 % к извлечению лотка, +3 % к извлечению желоба'
      }
    ]
  };

  const TOOLS_STRIP = [
    { name: 'Руки', icon: 'gold-nuggets', level: 2 },
    { name: 'Лоток', icon: 'empty-wood-bucket', level: 3 },
    { name: 'Лопата', icon: 'trench-spade', level: 0 },
    { name: 'Желоб', icon: 'gold-mine', level: 2 },
    { name: 'Уловитель', icon: 'gold-stack', level: 1 }
  ];

  // ------------------------------------------------------------------ Skills data

  const FREE_POINTS = 2;
  const CROWN_COST_POINTS = 4;

  const BRANCHES = [
    {
      id: 'hands', name: 'Руки', key: 'Q', icon: 'gold-nuggets',
      nodes: [
        { id: 'hands-0', name: 'Хват', rank: 2, max: 2, short: '+15 % к радиусу и +10 % к скорости подбора', desc: 'Радиус и скорость подбора самородков и рыбки: +15 % к радиусу и +10 % к скорости за ранг.', next: '+30 % к радиусу и +20 % к скорости подбора' },
        { id: 'hands-1', name: 'Вихрь', rank: 2, max: 2, short: '+8 % к скорости промывки лотком и копания', desc: 'Скорость промывки лотком и копания лопатой: +8 % за ранг.', next: '+16 % к скорости промывки и копания' },
        { id: 'hands-2', name: 'Чистюля', rank: 0, max: 2, short: '+4 % к извлечению мелкого золота', desc: 'Извлечение мелкого золота (лоток и желоб): +4 % за ранг.', next: '+4 % к извлечению мелкого золота' },
        { id: 'hands-3', name: 'Набитая рука', rank: 0, max: 2, short: '+10 % к объёму порции и загрузки', desc: 'Объём порции лотка и загрузки лопаты (и золото в них): +10 % за ранг.', next: '+10 % к объёму порции и загрузки' }
      ],
      crown: { id: 'hands-crown', name: 'Забойный азарт', short: 'Q: 8 с всё на 30 % быстрее; КД 60 с', desc: 'Q: 8 с все действия инструментами и промывка в лотке/желобе на 30 % быстрее; КД 60 с.', rank: 0 }
    },
    {
      id: 'sense', name: 'Чутьё', key: 'F', icon: 'miner',
      nodes: [
        { id: 'sense-0', name: 'Блеск', rank: 1, max: 2, short: '+30 % к дальности и яркости искр', desc: 'Дальность и яркость искр и бликов самородков: +30 % за ранг.', next: '+30 % к дальности и яркости искр' },
        { id: 'sense-1', name: 'Шлих', rank: 1, max: 2, short: '+25 % к шансу мелкого самородка в лотке', desc: 'Шанс мелкого самородка в порции лотка: +25 % за ранг; подсказка богатства в шлихе заметнее.', next: '+25 % к шансу мелкого самородка' },
        { id: 'sense-2', name: 'Рыбак', rank: 0, max: 2, short: '+25 % к шансу и награде рыбки', desc: 'Шанс появления рыбки и её награда: +25 % за ранг.', next: '+25 % к шансу появления и награде' },
        { id: 'sense-3', name: 'Фарт', rank: 0, max: 2, short: '+10 % к золоту самородков и гнёзд', desc: 'Золото самородков и богатых гнёзд: +10 % за ранг.', next: '+10 % к золоту самородков и гнёзд' }
      ],
      crown: { id: 'sense-crown', name: 'Золотой глаз', short: 'F: 4 с подсветка богатых ячеек; КД 25 с', desc: 'F: на 4 с подсвечивает богатые ячейки и самородки сквозь породу в радиусе 8 м; КД 25 с.', rank: 0 }
    },
    {
      id: 'dexterity', name: 'Сноровка', key: 'R', icon: 'trench-spade',
      nodes: [
        { id: 'dex-0', name: 'Лёгкий шаг', rank: 1, max: 2, short: '+8 % к скорости ходьбы', desc: 'Скорость ходьбы: +8 % за ранг; на 20 % меньше замедление в воде.', next: '+8 % к скорости ходьбы' },
        { id: 'dex-1', name: 'Быстрая рука', rank: 0, max: 2, short: '−15 % к задержке переключения и E', desc: 'Задержка переключения инструментов и длительность E/установки: −15 % за ранг.', next: '−15 % к задержке переключения и E' },
        { id: 'dex-2', name: 'Выдержка', rank: 0, max: 2, short: '+15 % к длительности лихорадки и навыков', desc: 'Длительность «лихорадки» и активных навыков: +15 % за ранг.', next: '+15 % к длительности лихорадки и навыков' },
        { id: 'dex-3', name: 'Кураж', rank: 0, max: 2, short: '+5 % ко всему намытому золоту', desc: 'Всё намытое золото: +5 % за ранг.', next: '+5 % ко всему намытому золоту' }
      ],
      crown: { id: 'dex-crown', name: 'Второе дыхание', short: 'R: 8 с +35 % к скорости и действиям; КД 45 с', desc: 'R: 8 с +35 % к скорости передвижения и действиям инструментами; вода не замедляет; переключение и E мгновенно; КД 45 с.', rank: 0 }
    }
  ];

  // ------------------------------------------------------------------ Build data

  const BUILD_ITEMS = [
    { id: 'sluice', name: 'Желоб', icon: 'gold-mine', desc: '5 загрузок · 12 с на загрузку · до 22–27 г за цикл · ставится на площадку у воды' },
    { id: 'rocker', name: 'Качающийся лоток', icon: 'beach-bucket', desc: '4 порции · качается сам · 18 с/порция · 3–4 г за порцию', locked: 'Откроется в Акте 2' },
    { id: 'gate', name: 'Промывочный шлюз', icon: 'gold-stack', desc: '8 загрузок · 8 с/загрузка · 4–6 г за загрузку', locked: 'Откроется в Акте 3' }
  ];

  // ------------------------------------------------------------------ App state

  const state = {
    screen: 'hud',
    tab: 'tools',
    skills: {},
    selectedSkill: 'hands-3',
    menuConfirm: false,
    menu: { overall: 80, music: 60, sfx: 75, sensitivity: 50, invertY: false, fullscreen: true }
  };

  BRANCHES.forEach(function (branch) {
    branch.nodes.forEach(function (node) { state.skills[node.id] = node.rank; });
    state.skills[branch.crown.id] = branch.crown.rank;
  });

  // ------------------------------------------------------------------ Elements

  const stage = document.getElementById('stage');
  const overlays = document.getElementById('overlay');
  const devbar = document.getElementById('devbar');

  function el(id) { return document.getElementById(id); }

  function escapeHtml(value) {
    return String(value).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  }

  // ------------------------------------------------------------------ HUD renderers

  function renderSlots(tool, unlocked) {
    return SLOTS.map(function (slot) {
      const locked = Boolean(slot.locked) || slot.n > unlocked;
      const classes = 'slot-item' + (slot.n === tool && !locked ? ' selected' : '') + (locked ? ' locked' : '');
      const iconHtml = locked ? LOCK_SVG : '<svg viewBox="0 0 48 48"><use href="#' + slot.icon + '"/></svg>';
      return '<div class="' + classes + '">' +
        '<div class="slot"><span class="slot-key">' + slot.n + '</span><span class="slot-icon">' + iconHtml + '</span></div>' +
        '<div class="slot-label">' + escapeHtml(slot.label) + '</div>' +
        '</div>';
    }).join('');
  }

  function renderHintCard(hint) {
    if (!hint) return '';
    let cls = 'hint-card';
    let html = '';
    if (hint.kind === 'warning') {
      cls += ' is-simple is-warning';
      html += '<div class="hint-row"><span class="hint-text">' + escapeHtml(hint.text) + '</span></div>';
      return { cls: cls, html: html };
    }
    if (hint.kind === 'sluice') {
      cls += ' is-sluice';
      html += '<div class="hint-title"><span class="hint-title-main">' + escapeHtml(hint.titleMain) + '</span>' +
        '<span class="hint-title-rest">' + escapeHtml(hint.titleRest) + '</span></div>';
      if (hint.status) html += '<div class="hint-status">' + escapeHtml(hint.status) + '</div>';
      if (typeof hint.progress === 'number') {
        html += '<div class="hint-progress"><div class="hint-progress-fill" style="width:' + Math.round(hint.progress * 100) + '%"></div></div>';
      }
    } else {
      cls += ' is-simple' + (hint.status ? ' has-status' : '');
      if (hint.status) html += '<div class="hint-status">' + escapeHtml(hint.status) + '</div>';
    }
    (hint.rows || []).forEach(function (segments) {
      html += '<div class="hint-row">' + segments.map(function (seg) {
        if (seg.sep) return '<span class="hint-sep">' + escapeHtml(seg.sep) + '</span>';
        let s = '';
        if (seg.prefix) s += '<span class="hint-prefix">' + escapeHtml(seg.prefix) + '</span>';
        if (seg.key) s += '<kbd class="keycap">' + escapeHtml(seg.key) + '</kbd>';
        if (seg.text) s += '<span class="hint-text">' + escapeHtml(seg.text) + '</span>';
        return s;
      }).join('') + '</div>';
    });
    return { cls: cls, html: html };
  }

  function renderHud(def) {
    el('goalNum').textContent = def.goal.num;
    el('goalName').textContent = def.goal.name;
    el('goalFill').style.width = Math.round(def.goal.pct * 100) + '%';
    el('goalText').textContent = def.goal.text;
    el('goalText').parentElement.classList.toggle('is-done', Boolean(def.goal.done));

    el('totalValue').textContent = formatGrams(def.totalDg);
    el('totalFill').style.width = Math.min(100, (def.totalDg / GOAL_DG) * 100) + '%';
    el('totalPercent').textContent = formatPercent(def.totalDg);

    el('coinsValue').textContent = formatInt(def.coins);
    const levelText = el('levelText');
    if (def.levelMax) {
      levelText.innerHTML = '<b>' + escapeHtml(def.level) + '</b> · максимум демо';
    } else {
      levelText.innerHTML = '<b>' + escapeHtml(def.level) + '</b> · ' + formatInt(def.xp) + ' / ' + formatInt(def.xpMax) + ' XP';
    }
    el('xpFill').style.width = Math.min(100, (def.xp / def.xpMax) * 100) + '%';
    document.querySelector('.status').classList.toggle('is-levelup', Boolean(def.levelUp));

    el('slots').innerHTML = renderSlots(def.tool, def.unlocked || 3);

    const ringWrap = el('ringWrap');
    const hasRing = typeof def.ring === 'number';
    ringWrap.style.display = hasRing ? 'block' : 'none';
    el('crosshair').classList.toggle('is-ring', hasRing);
    if (hasRing) {
      el('ringFill').style.strokeDashoffset = String(RING_C * (1 - Math.max(0, Math.min(1, def.ring))));
    }
    el('washLabel').hidden = !def.washLabel;

    const card = renderHintCard(def.hint);
    const hintCard = el('hintCard');
    if (card) {
      hintCard.className = card.cls;
      hintCard.innerHTML = card.html;
      hintCard.hidden = false;
    } else {
      hintCard.hidden = true;
      hintCard.innerHTML = '';
    }

    const toasts = el('toasts');
    toasts.innerHTML = (def.toasts || []).map(function (t, index) {
      const cls = 'toast' + (t.kind ? ' toast--' + t.kind : '');
      const icon = t.kind === 'gold' ? img('gold', 'gold-nuggets') : '';
      return '<div class="' + cls + '" style="animation-delay:' + (index * 0.06) + 's">' + icon + '<span>' + escapeHtml(t.text) + '</span></div>';
    }).join('');

    const ctx = el('contextHint');
    if (def.context) {
      ctx.textContent = def.context;
      ctx.classList.toggle('is-accent', Boolean(def.contextAccent));
      ctx.hidden = false;
    } else {
      ctx.hidden = true;
    }
  }

  // ------------------------------------------------------------------ Overlay renderers

  function coinsChip(coins) {
    return '<div class="win-chip"><span class="coin-badge" aria-hidden="true"><svg viewBox="0 0 48 48"><use href="#icon-coin"/></svg></span>' +
      formatInt(coins) + '<small>монет</small></div>';
  }

  function footHints(items) {
    return items.map(function (it) {
      return '<span class="kh"><kbd>' + escapeHtml(it[0]) + '</kbd>' + escapeHtml(it[1]) + '</span>';
    }).join('');
  }

  // ---------- Tab ----------

  function renderTabWindow() {
    const activeTab = state.tab;
    const cards = UPGRADES[activeTab] || [];
    const tabsHtml = TAB_NAMES.map(function (t) {
      return '<button type="button" class="tab' + (t.id === activeTab ? ' is-active' : '') + '" data-tab="' + t.id + '">' + escapeHtml(t.label) + '</button>';
    }).join('');
    const stripHtml = TOOLS_STRIP.map(function (tool) {
      return '<span class="tool-chip">' + img('gold', tool.icon) + escapeHtml(tool.name) + ' <b>ур. ' + tool.level + '</b></span>';
    }).join('');
    const cardsHtml = cards.map(function (card) {
      const pips = [];
      for (let i = 0; i < card.max; i++) pips.push('<span class="pip' + (i < card.level ? ' on' : '') + '"></span>');
      const isMax = card.level >= card.max;
      const missing = card.price - TAB_COINS;
      const canBuy = !isMax && missing <= 0;
      let buyHtml;
      if (isMax) {
        buyHtml = '<div class="price">Максимум</div><div class="btn" disabled>Максимальный уровень</div>';
      } else {
        buyHtml = '<div class="price">' + img('gold', 'coins-pile') + formatInt(card.price) + '</div>' +
          '<div class="card-buy-col"><button type="button" class="btn ' + (canBuy ? 'btn-primary' : 'btn-ghost') + '"' + (canBuy ? '' : ' disabled') + '>' +
          (canBuy ? 'Купить' : 'Не хватает монет') + '</button>' +
          (canBuy ? '' : '<div class="price-missing">Не хватает ' + formatInt(missing) + ' монет</div>') + '</div>';
      }
      return '<article class="card' + (isMax ? ' is-max' : '') + '">' +
        '<div class="card-head"><div class="card-icon">' + img('gold', card.icon) + '</div>' +
        '<div><div class="card-name">' + escapeHtml(card.name) + '</div><div class="card-tab">' + escapeHtml(card.tabName) + '</div></div></div>' +
        '<div class="pips">' + pips.join('') + '</div>' +
        '<div class="card-level">Уровень ' + card.level + ' из ' + card.max + '</div>' +
        '<div class="card-effect">' + card.effect + '</div>' +
        '<div class="card-next' + (isMax ? ' is-max' : '') + '">' + (isMax ? 'Дальше улучшать некуда' : card.next) + '</div>' +
        '<div class="card-buy">' + buyHtml + '</div>' +
        '</article>';
    }).join('');

    return '<div class="window win-tab">' +
      '<div class="win-head"><div><h1 class="win-title">Снаряжение</h1><div class="win-sub">Улучшения покупаются за монеты и действуют сразу, в том числе на установленный желоб</div></div>' + coinsChip(TAB_COINS) + '</div>' +
      '<div class="tools-strip">' + stripHtml + '</div>' +
      '<div class="tabs">' + tabsHtml + '</div>' +
      '<div class="cards">' + cardsHtml + '</div>' +
      '<div class="win-foot"><span>Мир на паузе · монеты списываются сразу · апгрейды не сбрасываются</span><span class="foot-hints">' + footHints([['TAB', 'Закрыть'], ['ESC', 'Назад']]) + '</span></div>' +
      '</div>';
  }

  // ---------- Skills ----------

  function branchPoints(branch) {
    let points = 0;
    branch.nodes.forEach(function (node) { points += state.skills[node.id] || 0; });
    return points;
  }

  function findSkill(id) {
    for (let b = 0; b < BRANCHES.length; b++) {
      const branch = BRANCHES[b];
      for (let n = 0; n < branch.nodes.length; n++) {
        if (branch.nodes[n].id === id) return { branch: branch, node: branch.nodes[n], crown: false };
      }
      if (branch.crown.id === id) return { branch: branch, node: branch.crown, crown: true };
    }
    return null;
  }

  function nodePipsHtml(rank, max) {
    const pips = [];
    for (let i = 0; i < max; i++) pips.push('<span class="pip' + (i < rank ? ' on' : '') + '"></span>');
    return pips.join('');
  }

  function renderSkillsWindow() {
    const colsHtml = BRANCHES.map(function (branch) {
      const points = branchPoints(branch);
      const crownReady = points >= CROWN_COST_POINTS;
      const crown = branch.crown;
      const crownRank = state.skills[crown.id] || 0;
      const crownAvailable = crownReady && crownRank === 0;
      const crownClasses = 'node node--crown' + (crownAvailable ? ' is-available' : '') + (crownRank > 0 ? ' is-selected-crown' : '') +
        (crownRank === 0 && !crownReady ? ' is-locked' : '') + (state.selectedSkill === crown.id ? ' is-selected' : '');
      const crownTag = crownRank > 0 ? 'Венец · открыт' : (crownAvailable ? 'Венец · доступен за 1 очко' : 'Венец · нужно 4 очка в ветке');
      const crownPips = crownRank > 0 ? '<span class="node-pips"><span class="pip on"></span></span>' : (crownReady ? '<span class="node-pips">' + img('gold', 'gold-stack') + '</span>' : LOCK_SVG);

      const nodesHtml = branch.nodes.map(function (node) {
        const rank = state.skills[node.id] || 0;
        const classes = 'node' + (rank === 0 ? ' is-locked' : '') + (state.selectedSkill === node.id ? ' is-selected' : '') + (rank >= node.max ? ' is-max' : '');
        return '<button type="button" class="' + classes + '" data-skill="' + node.id + '">' +
          '<span class="node-ico">' + img(rank > 0 ? 'gold' : 'muted', branch.icon) + '</span>' +
          '<span class="node-body"><span class="node-name">' + escapeHtml(node.name) + '</span>' +
          '<span class="node-effect" style="display:block">' + escapeHtml(node.short) + '</span></span>' +
          '<span class="node-pips">' + nodePipsHtml(rank, node.max) + '</span>' +
          '</button>';
      }).join('');

      return '<section class="branch' + (crownReady ? ' is-ready' : '') + '">' +
        '<div class="branch-head"><span class="branch-icon">' + img(crownReady ? 'gold' : 'cream', branch.icon) + '</span>' +
        '<span class="branch-name">' + escapeHtml(branch.name) + '</span><kbd class="keycap keycap--dark" style="margin-right:0">' + branch.key + '</kbd>' +
        '<span class="branch-progress"><b>' + points + ' / ' + CROWN_COST_POINTS + ' до венца</b>' + (crownReady ? 'венец доступен' : 'пассивных очков') + '</span></div>' +
        nodesHtml +
        '<button type="button" class="' + crownClasses + '" data-skill="' + crown.id + '">' +
        '<span class="node-ico">' + img(crownAvailable || crownRank > 0 ? 'gold' : 'muted', crown.icon || 'gold-stack') + '</span>' +
        '<span class="node-body"><span class="node-name">★ ' + escapeHtml(crown.name) + '</span>' +
        '<span class="node-tag">' + escapeHtml(crownTag) + '</span>' +
        '<span class="node-effect" style="display:block">' + escapeHtml(crown.short) + '</span></span>' +
        crownPips +
        '</button>' +
        '</section>';
    }).join('');

    return '<div class="window win-skills">' +
      '<div class="win-head"><div><h1 class="win-title">Навыки</h1><div class="win-sub">Очки дают уровни и закрытие участков · сброс бесплатный в любой момент</div></div></div>' +
      '<div class="skill-cols">' + colsHtml + '</div>' +
      '<div class="skill-detail" id="skillDetail">' + renderSkillDetail() + '</div>' +
      '<div class="win-foot"><span class="points">Свободных очков: <b>' + FREE_POINTS + '</b></span>' +
      '<button type="button" class="btn btn-ghost btn-sm">Сбросить навыки · бесплатно</button>' +
      '<span class="foot-hints">' + footHints([['ESC', 'Назад']]) + '</span></div>' +
      '</div>';
  }

  function renderSkillDetail() {
    const found = findSkill(state.selectedSkill) || findSkill('hands-3');
    const branch = found.branch;
    const node = found.node;
    const rank = state.skills[node.id] || 0;
    const max = found.crown ? 1 : node.max;
    const points = branchPoints(branch);
    const icon = found.crown ? 'gold-stack' : branch.icon;

    let rankLabel;
    let nextText;
    let nextWarn = false;
    let costText;
    let button;
    let buttonEnabled = false;

    if (found.crown) {
      rankLabel = rank > 0 ? 'открыт' : 'не открыт';
      if (rank > 0) {
        nextText = 'Активный навык открыт: ' + node.short + '.';
        costText = 'Занято 1 очко';
        button = '<button type="button" class="btn" disabled>Открыт</button>';
      } else if (points < CROWN_COST_POINTS) {
        nextText = 'Нужно 4 очка в ветке «' + branch.name + '» (вложено ' + points + ' / 4).';
        nextWarn = true;
        costText = 'Стоимость: <b>1 очко</b>';
        button = '<button type="button" class="btn" disabled>Нужно 4 очка в ветке</button>';
      } else {
        nextText = 'Условие выполнено — венец можно открыть за 1 очко.';
        costText = 'Стоимость: <b>1 очко</b>';
        buttonEnabled = true;
      }
    } else {
      rankLabel = 'ранг ' + rank + ' / ' + max;
      if (rank >= max) {
        nextText = 'Максимальный ранг.';
        costText = 'Вложено очков: ' + rank;
        button = '<button type="button" class="btn" disabled>Максимальный ранг</button>';
      } else {
        nextText = 'Следующий ранг: ' + node.next + '.';
        costText = 'Стоимость: <b>1 очко</b>';
        if (FREE_POINTS > 0) {
          buttonEnabled = true;
        } else {
          button = '<button type="button" class="btn" disabled>Нет свободных очков</button>';
        }
      }
    }
    if (buttonEnabled) button = '<button type="button" class="btn btn-primary">Вложить очко</button>';

    const pips = found.crown ? '' : '<span class="pips" style="display:inline-flex;vertical-align:middle;margin-left:10px">' + nodePipsHtml(rank, max) + '</span>';

    return '<div class="skill-detail-icon">' + img(rank > 0 || buttonEnabled ? 'gold' : 'cream', icon) + '</div>' +
      '<div class="skill-detail-main">' +
      '<div class="skill-detail-name">' + (found.crown ? '★ ' : '') + escapeHtml(node.name) + '<span class="rank">' + escapeHtml(rankLabel) + '</span>' + pips + '</div>' +
      '<div class="skill-detail-desc">' + escapeHtml(node.desc) + '</div>' +
      '<div class="skill-detail-next' + (nextWarn ? ' is-warn' : '') + '">' + escapeHtml(nextText) + '</div>' +
      '</div>' +
      '<div class="skill-detail-side"><span class="skill-cost">' + costText + '</span>' + button + '</div>';
  }

  // ---------- Build ----------

  function renderBuildWindow(installed) {
    const rowsHtml = BUILD_ITEMS.map(function (item) {
      if (item.locked) {
        return '<div class="build-row is-locked">' +
          '<div class="build-ico">' + img('muted', item.icon) + '</div>' +
          '<div class="build-body"><div class="build-name">' + escapeHtml(item.name) + '</div><div class="build-desc">' + escapeHtml(item.desc) + '</div></div>' +
          '<div class="build-side"><span class="chip chip--locked">' + LOCK_SVG + escapeHtml(item.locked) + '</span></div>' +
          '</div>';
      }
      const activeRow = !installed;
      return '<div class="build-row' + (activeRow ? ' is-active' : '') + '">' +
        '<div class="build-ico">' + img(activeRow ? 'gold' : 'cream', item.icon) + '</div>' +
        '<div class="build-body"><div class="build-name">' + escapeHtml(item.name) + '</div><div class="build-desc">' + escapeHtml(item.desc) + '</div></div>' +
        '<div class="build-side">' +
        (installed
          ? '<span class="chip chip--installed">Установлен</span><button type="button" class="btn" disabled>Установлен</button>'
          : '<span class="chip chip--free">Не установлен</span><button type="button" class="btn btn-primary">Установить</button>') +
        '</div></div>';
    }).join('');

    return '<div class="window win-build">' +
      '<div class="win-head"><div><h1 class="win-title">Строительство</h1><div class="win-sub">Выберите оборудование, затем наведитесь на площадку у воды</div></div></div>' +
      '<div class="build-list">' + rowsHtml + '</div>' +
      '<div class="win-foot"><span>На каждый тип оборудования — один экземпляр · перенос и удаление бесплатны</span><span class="foot-hints">' + footHints([['ЛКМ', 'Выбрать'], ['ESC', 'Закрыть']]) + '</span></div>' +
      '</div>';
  }

  // ---------- Menu ----------

  function sliderRow(id, label, value) {
    return '<div class="menu-row">' +
      '<span class="menu-label">' + escapeHtml(label) + '</span>' +
      '<input class="slider" type="range" min="0" max="100" value="' + value + '" data-menu="' + id + '" style="--fill:' + value + '%">' +
      '<span class="menu-value" data-menu-value="' + id + '">' + value + '</span>' +
      '</div>';
  }

  function toggleRow(id, label, on) {
    return '<div class="menu-row">' +
      '<span class="menu-label" style="flex:1 1 auto">' + escapeHtml(label) + '</span>' +
      '<button type="button" class="toggle' + (on ? ' on' : '') + '" data-toggle="' + id + '" aria-pressed="' + (on ? 'true' : 'false') + '"></button>' +
      '</div>';
  }

  function renderMenuWindow() {
    const m = state.menu;
    const confirmHtml = state.menuConfirm
      ? '<div class="confirm"><div class="confirm-text">Начать заново?<small>Весь прогресс «Верховья» будет потерян: золото, улучшения и навыки.</small></div>' +
        '<button type="button" class="btn btn-ghost btn-sm" data-menu-cancel="1">Отмена</button>' +
        '<button type="button" class="btn btn-solid-danger btn-sm">Да, начать заново</button></div>'
      : '';

    return '<div class="window win-menu">' +
      '<div class="win-head"><div><h1 class="win-title">Меню</h1><div class="win-sub">Мир на паузе · игра автоматически сохраняется</div></div></div>' +
      '<div class="menu-top"><button type="button" class="btn btn-primary btn-lg" data-menu-continue="1">Продолжить</button><span class="version">Верховье · этап 2 · v0.2</span></div>' +
      '<div class="menu-section"><div class="menu-section-title">Звук</div>' +
      sliderRow('overall', 'Громкость: общая', m.overall) +
      sliderRow('music', 'Музыка', m.music) +
      sliderRow('sfx', 'Эффекты', m.sfx) +
      '</div>' +
      '<div class="menu-section"><div class="menu-section-title">Управление</div>' +
      sliderRow('sensitivity', 'Чувствительность мыши', m.sensitivity) +
      toggleRow('invertY', 'Инвертировать Y', m.invertY) +
      toggleRow('fullscreen', 'Полноэкранный режим', m.fullscreen) +
      '</div>' +
      '<div class="menu-section"><div class="menu-actions">' +
      '<button type="button" class="btn btn-danger" data-menu-reset="1">Начать заново</button>' +
      '<button type="button" class="btn btn-ghost">Выйти в Windows</button>' +
      '</div>' + confirmHtml + '</div>' +
      '<div class="win-foot"><span>Выход в Windows сохраняет игру</span><span class="foot-hints">' + footHints([['ESC', 'Продолжить']]) + '</span></div>' +
      '</div>';
  }

  // ---------- Final ----------

  const FINAL_STATS = [
    { value: '56:42', label: 'Время в игре' },
    { value: '1 000,0<small>г</small>', label: 'Намыто', gold: true },
    { value: '11', label: 'Самородков собрано' },
    { value: '6', label: 'Уровень · Старатель' },
    { value: '20<small>из 25</small>', label: 'Уровней улучшений' },
    { value: '5', label: 'Очков навыков вложено' },
    { value: 'да', label: 'Золотая рыбка' },
    { value: '7 / 7', label: 'Целей выполнено' }
  ];

  function renderFinalScreen() {
    const statsHtml = FINAL_STATS.map(function (stat) {
      return '<div class="stat' + (stat.gold ? ' is-gold' : '') + '"><div class="stat-value">' + stat.value + '</div><div class="stat-label">' + escapeHtml(stat.label) + '</div></div>';
    }).join('');
    return '<div class="final-screen"><div class="final-inner">' +
      '<div class="final-eyebrow">Верховье пройдено</div>' +
      '<h1 class="final-title">Ты прошёл демку!</h1>' +
      '<div class="final-sub">Верховье пройдено · Намыто <b>1 000,0 г</b></div>' +
      '<div class="final-stats">' + statsHtml + '</div>' +
      '<div class="final-actions">' +
      '<button type="button" class="btn btn-primary btn-xl" data-final="continue">Играть ещё</button>' +
      '<button type="button" class="btn btn-ghost btn-lg" data-final="restart">Начать заново</button>' +
      '<button type="button" class="btn btn-ghost btn-lg" data-final="exit">Выйти</button>' +
      '</div>' +
      '<div class="final-note">Дальше — «Порог» и путь к тонне. Продолжение — в полной версии.</div>' +
      '</div></div>';
  }

  // ------------------------------------------------------------------ Screen router

  function setScreen(id) {
    const hudDef = HUD_STATES[id];
    const isTab = Boolean(TAB_STATES[id]);
    const isSkills = id === 'skills';
    const isBuild = id === 'build' || id === 'build-installed';
    const isMenu = id === 'menu' || id === 'menu-confirm';
    const isFinal = id === 'final';

    state.screen = id;
    if (isTab) state.tab = TAB_STATES[id].tab;
    if (id === 'menu') state.menuConfirm = false;
    if (id === 'menu-confirm') state.menuConfirm = true;

    const overlayOpen = !hudDef && !isFinal;
    stage.classList.toggle('overlay-open', overlayOpen);
    stage.classList.toggle('final-open', isFinal);

    if (hudDef) {
      renderHud(hudDef);
    } else if (!isFinal) {
      // Keep the last HUD snapshot underneath the overlay (dimmed by CSS).
      if (!stage.dataset.hudReady) {
        renderHud(HUD_STATES['hud-sluice']);
        stage.dataset.hudReady = '1';
      }
    }

    if (isTab) {
      overlays.innerHTML = renderTabWindow();
      overlays.hidden = false;
    } else if (isSkills) {
      refreshSkills();
      overlays.hidden = false;
    } else if (isBuild) {
      overlays.innerHTML = renderBuildWindow(id === 'build-installed');
      overlays.hidden = false;
    } else if (isMenu) {
      overlays.innerHTML = renderMenuWindow();
      overlays.hidden = false;
    } else if (isFinal) {
      overlays.innerHTML = renderFinalScreen();
      overlays.hidden = false;
    } else {
      overlays.hidden = true;
      overlays.innerHTML = '';
    }

    updateDevbar();
    if (history.replaceState) {
      history.replaceState(null, '', '?state=' + encodeURIComponent(id));
    }
  }

  function refreshSkills() {
    overlays.innerHTML = renderSkillsWindow();
  }

  // ------------------------------------------------------------------ Events

  overlays.addEventListener('click', function (event) {
    const target = event.target;

    const tabButton = target.closest('[data-tab]');
    if (tabButton) {
      state.tab = tabButton.getAttribute('data-tab');
      overlays.innerHTML = renderTabWindow();
      return;
    }

    const skillButton = target.closest('[data-skill]');
    if (skillButton) {
      state.selectedSkill = skillButton.getAttribute('data-skill');
      refreshSkills();
      return;
    }

    const toggle = target.closest('[data-toggle]');
    if (toggle) {
      const id = toggle.getAttribute('data-toggle');
      state.menu[id] = !state.menu[id];
      toggle.classList.toggle('on', state.menu[id]);
      toggle.setAttribute('aria-pressed', state.menu[id] ? 'true' : 'false');
      return;
    }

    if (target.closest('[data-menu-reset]')) {
      setScreen('menu-confirm');
      return;
    }
    if (target.closest('[data-menu-cancel]')) {
      setScreen('menu');
      return;
    }
    if (target.closest('[data-menu-continue]')) {
      setScreen('hud');
      return;
    }

    const finalButton = target.closest('[data-final]');
    if (finalButton) {
      const action = finalButton.getAttribute('data-final');
      if (action === 'continue') setScreen('hud-done');
      if (action === 'restart') setScreen('menu-confirm');
      return;
    }
  });

  overlays.addEventListener('input', function (event) {
    const slider = event.target.closest('[data-menu]');
    if (!slider) return;
    const id = slider.getAttribute('data-menu');
    const value = Number(slider.value);
    state.menu[id] = value;
    slider.style.setProperty('--fill', value + '%');
    const out = overlays.querySelector('[data-menu-value="' + id + '"]');
    if (out) out.textContent = String(value);
  });

  // ------------------------------------------------------------------ Dev bar

  const DEV_GROUPS = [
    {
      label: 'HUD',
      items: ['hud', 'hud-wash', 'hud-sluice', 'hud-full', 'hud-build', 'hud-remove', 'hud-warn', 'hud-done']
    },
    {
      label: 'Экраны',
      items: ['tab-tools', 'tab-mech', 'tab-wash', 'skills', 'build', 'build-installed', 'menu', 'final']
    }
  ];

  function labelFor(id) {
    if (HUD_STATES[id]) return HUD_STATES[id].label;
    if (TAB_STATES[id]) return TAB_STATES[id].label;
    if (id === 'skills') return 'K · Навыки';
    if (id === 'build') return 'B · Строительство';
    if (id === 'build-installed') return 'B · желоб установлен';
    if (id === 'menu') return 'Esc · Меню';
    if (id === 'menu-confirm') return 'Esc · подтверждение';
    if (id === 'final') return 'Финал';
    return id;
  }

  function buildDevbar() {
    devbar.innerHTML = DEV_GROUPS.map(function (group) {
      return '<span class="dev-group"><span class="dev-label">' + escapeHtml(group.label) + '</span>' +
        group.items.map(function (id) {
          return '<button type="button" class="dev-btn" data-dev="' + id + '">' + escapeHtml(labelFor(id)) + '</button>';
        }).join('') + '</span>';
    }).join('');
    devbar.addEventListener('click', function (event) {
      const button = event.target.closest('[data-dev]');
      if (!button) return;
      setScreen(button.getAttribute('data-dev'));
    });
  }

  function updateDevbar() {
    devbar.querySelectorAll('[data-dev]').forEach(function (button) {
      button.classList.toggle('is-active', button.getAttribute('data-dev') === state.screen);
    });
  }

  // ------------------------------------------------------------------ Scale & init

  function fitStage() {
    const viewport = document.getElementById('viewport');
    if (!viewport) return;
    const scale = Math.min(viewport.clientWidth / 1920, viewport.clientHeight / 1080);
    stage.style.transform = 'translate(-50%, -50%) scale(' + scale + ')';
  }

  function readInitialScreen() {
    const params = new URLSearchParams(window.location.search);
    if (params.has('clean')) document.body.classList.add('clean');
    const fromQuery = params.get('screen') || params.get('state');
    if (fromQuery && (HUD_STATES[fromQuery] || TAB_STATES[fromQuery] || ['skills', 'build', 'build-installed', 'menu', 'menu-confirm', 'final'].indexOf(fromQuery) >= 0)) {
      return fromQuery;
    }
    const fromHash = window.location.hash.replace(/^#/, '');
    if (fromHash && (HUD_STATES[fromHash] || TAB_STATES[fromHash] || ['skills', 'build', 'build-installed', 'menu', 'menu-confirm', 'final'].indexOf(fromHash) >= 0)) {
      return fromHash;
    }
    return 'hud';
  }

  function init() {
    buildDevbar();
    setScreen(readInitialScreen());
    fitStage();
    window.addEventListener('resize', fitStage);
  }

  init();
})();
