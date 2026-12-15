(function () {
  'use strict';

  const RING_CIRCUMFERENCE = 2 * Math.PI * 28;
  const GOAL_DG = 10000; // 1 000 г = 10 000 dg

  // Состояния минимального HUD серого прототипа (этап 1).
  // coins всегда равны totalDg: автосдача 1 г = 10 монет, 0,1 г = 1 монета.
  const STATES = [
    {
      id: 'idle',
      label: 'Свободный обзор',
      tool: 1,
      totalDg: 0,
      hint: null
    },
    {
      id: 'nugget',
      label: 'Руки · самородок',
      tool: 1,
      totalDg: 125,
      hand: true,
      hint: {
        kind: 'simple',
        rows: [[{ key: 'ЛКМ', text: 'Подобрать самородок' }]]
      }
    },
    {
      id: 'panTake',
      label: 'Лоток · зачерпнуть',
      tool: 2,
      totalDg: 125,
      hint: {
        kind: 'simple',
        rows: [[{ key: 'ЛКМ', text: 'зачерпнуть' }]]
      }
    },
    {
      id: 'panWash',
      label: 'Лоток · промывка',
      tool: 2,
      totalDg: 125,
      ring: 0.42,
      washLabel: true,
      hint: null
    },
    {
      id: 'panPaused',
      label: 'Лоток · пауза',
      tool: 2,
      totalDg: 125,
      ring: 0.42,
      hint: {
        kind: 'simple',
        rows: [
          [{ text: 'Удерживайте ЛКМ, чтобы промыть породу' }],
          [{ key: 'ПКМ', text: 'слить хвосты' }]
        ]
      }
    },
    {
      id: 'noWater',
      label: 'Лоток · нужна вода',
      tool: 2,
      totalDg: 125,
      ring: 0.42,
      hint: {
        kind: 'simple',
        warning: true,
        rows: [[{ text: 'Нужна вода' }]]
      }
    },
    {
      id: 'shovelDig',
      label: 'Лопата · копнуть',
      tool: 3,
      totalDg: 0,
      hint: {
        kind: 'simple',
        rows: [[{ key: 'ЛКМ', text: 'копнуть' }]]
      }
    },
    {
      id: 'shovelDigging',
      label: 'Лопата · копаю',
      tool: 3,
      totalDg: 0,
      ring: 0.58,
      hint: {
        kind: 'simple',
        rows: [[{ key: 'ЛКМ', text: 'копнуть' }]]
      }
    },
    {
      id: 'sluiceEmpty',
      label: 'Желоб · пусто',
      tool: 3,
      totalDg: 0,
      hint: {
        kind: 'sluice',
        title: 'ЖЕЛОБ',
        titleRest: '· пусто',
        rows: [[{ prefix: 'Лопата:', key: 'ЛКМ', text: 'загрузить породу' }]]
      }
    },
    {
      id: 'sluiceWashing',
      label: 'Желоб · промывка',
      tool: 3,
      totalDg: 1284,
      hint: {
        kind: 'sluice',
        title: 'ЖЕЛОБ',
        titleRest: '· загрузки 3/5',
        status: 'Промывается 2,4 г · осталось 6 с',
        progress: 0.52,
        rows: [[{ key: 'E', text: 'Забрать концентрат · 11,8 г' }]]
      }
    },
    {
      id: 'sluiceFull',
      label: 'Желоб · полон',
      tool: 3,
      totalDg: 1284,
      hint: {
        kind: 'sluice',
        title: 'ЖЕЛОБ ПОЛОН',
        titleRest: '· 5/5',
        rows: [[{ key: 'E', text: 'Забрать концентрат · 19,6 г' }]]
      }
    },
    {
      id: 'sluiceBlocked',
      label: 'Желоб полон · отказ',
      tool: 3,
      totalDg: 1284,
      hint: {
        kind: 'simple',
        warning: true,
        rows: [[{ text: 'Желоб полон — заберите концентрат (E)' }]]
      }
    },
    {
      id: 'build',
      label: 'Стройка · B',
      tool: 3,
      totalDg: 1284,
      hint: {
        kind: 'simple',
        status: 'Режим строительства',
        rows: [[
          { key: 'ЛКМ', text: 'поставить' },
          { sep: '·' },
          { key: 'ПКМ', text: 'отмена' }
        ]]
      }
    },
    {
      id: 'remove',
      label: 'Удаление · X',
      tool: 3,
      totalDg: 1284,
      hint: {
        kind: 'simple',
        status: 'Убрать желоб',
        rows: [[
          { key: 'ЛКМ', text: 'Убрать' },
          { sep: '·' },
          { key: 'ПКМ', text: 'Отмена' }
        ]]
      }
    },
    {
      id: 'removeBlocked',
      label: 'Удаление · отказ',
      tool: 3,
      totalDg: 1284,
      hint: {
        kind: 'simple',
        warning: true,
        rows: [[{ text: 'Сначала заберите концентрат (E)' }]]
      }
    }
  ];

  const els = {
    stageWrap: document.getElementById('stageWrap'),
    stage: document.getElementById('stage'),
    totalValue: document.getElementById('totalValue'),
    totalFill: document.getElementById('totalFill'),
    coinsValue: document.getElementById('coinsValue'),
    crosshair: document.getElementById('crosshair'),
    washRing: document.getElementById('washRing'),
    ringFill: document.getElementById('ringFill'),
    washLabel: document.getElementById('washLabel'),
    hintCard: document.getElementById('hintCard'),
    slots: document.getElementById('slots'),
    stateButtons: document.getElementById('stateButtons')
  };

  let activeStateId = 'idle';

  function formatInt(value) {
    return String(value).replace(/\B(?=(\d{3})+(?!\d))/g, ' ');
  }

  function formatGrams(tenths) {
    const whole = Math.floor(tenths / 10);
    const fraction = tenths % 10;
    return formatInt(whole) + ',' + fraction;
  }

  function findState(id) {
    return STATES.find(function (state) { return state.id === id; }) || STATES[0];
  }

  function renderHint(hint) {
    const card = els.hintCard;
    card.replaceChildren();

    if (!hint) {
      card.hidden = true;
      card.className = 'hint-card';
      return;
    }

    card.hidden = false;
    card.className = 'hint-card is-' + hint.kind;
    if (hint.warning) {
      card.classList.add('is-warning');
    }
    if (hint.status) {
      card.classList.add('has-status');
    }

    if (hint.title) {
      const title = document.createElement('div');
      title.className = 'hint-title';
      const main = document.createElement('span');
      main.className = 'hint-title-main';
      main.textContent = hint.title;
      title.appendChild(main);
      if (hint.titleRest) {
        const rest = document.createElement('span');
        rest.className = 'hint-title-rest';
        rest.textContent = hint.titleRest;
        title.appendChild(rest);
      }
      card.appendChild(title);
    }

    if (hint.status) {
      const status = document.createElement('div');
      status.className = 'hint-status';
      status.textContent = hint.status;
      card.appendChild(status);
    }

    if (typeof hint.progress === 'number') {
      const progress = document.createElement('div');
      progress.className = 'hint-progress';
      const fill = document.createElement('div');
      fill.className = 'hint-progress-fill';
      fill.style.width = Math.round(hint.progress * 100) + '%';
      progress.appendChild(fill);
      card.appendChild(progress);
    }

    (hint.rows || []).forEach(function (segments) {
      const row = document.createElement('div');
      row.className = 'hint-row';
      segments.forEach(function (segment) {
        if (segment.sep) {
          const sep = document.createElement('span');
          sep.className = 'hint-sep';
          sep.textContent = segment.sep;
          row.appendChild(sep);
          return;
        }
        if (segment.prefix) {
          const prefix = document.createElement('span');
          prefix.className = 'hint-prefix';
          prefix.textContent = segment.prefix;
          row.appendChild(prefix);
        }
        if (segment.key) {
          const key = document.createElement('kbd');
          key.className = 'keycap';
          key.textContent = segment.key;
          row.appendChild(key);
        }
        if (segment.text) {
          const text = document.createElement('span');
          text.className = 'hint-text';
          text.textContent = segment.text;
          row.appendChild(text);
        }
      });
      card.appendChild(row);
    });
  }

  function renderState(state) {
    activeStateId = state.id;

    els.totalValue.textContent = formatGrams(state.totalDg);
    const percent = Math.max(0, Math.min(100, (state.totalDg / GOAL_DG) * 100));
    els.totalFill.style.width = percent + '%';
    els.coinsValue.textContent = formatInt(state.totalDg);

    const isHand = Boolean(state.hand);
    const hasRing = typeof state.ring === 'number';
    els.crosshair.classList.toggle('is-hand', isHand);
    els.crosshair.classList.toggle('is-ring', hasRing && !isHand);

    if (hasRing) {
      const offset = RING_CIRCUMFERENCE * (1 - Math.max(0, Math.min(1, state.ring)));
      els.ringFill.style.strokeDasharray = String(RING_CIRCUMFERENCE);
      els.ringFill.style.strokeDashoffset = String(offset);
    }

    els.washLabel.hidden = !state.washLabel;
    renderHint(state.hint);

    els.slots.querySelectorAll('.slot-item').forEach(function (item) {
      item.classList.toggle('selected', Number(item.dataset.tool) === state.tool);
    });

    els.stateButtons.querySelectorAll('.state-button').forEach(function (button) {
      button.classList.toggle('is-active', button.dataset.state === state.id);
    });
  }

  function buildStateButtons() {
    STATES.forEach(function (state) {
      const button = document.createElement('button');
      button.type = 'button';
      button.className = 'state-button';
      button.dataset.state = state.id;
      button.textContent = state.label;
      button.addEventListener('click', function () {
        renderState(state);
      });
      els.stateButtons.appendChild(button);
    });
  }

  function fitStage() {
    const width = els.stageWrap.clientWidth;
    const height = els.stageWrap.clientHeight;
    const scale = Math.min(width / 1920, height / 1080);
    els.stage.style.transform = 'scale(' + scale + ')';
  }

  function readInitialStateId() {
    const params = new URLSearchParams(window.location.search);
    const fromQuery = params.get('state');
    if (fromQuery && STATES.some(function (state) { return state.id === fromQuery; })) {
      return fromQuery;
    }
    const fromHash = window.location.hash.replace(/^#/, '');
    if (fromHash && STATES.some(function (state) { return state.id === fromHash; })) {
      return fromHash;
    }
    return 'idle';
  }

  function init() {
    const params = new URLSearchParams(window.location.search);
    if (params.has('clean')) {
      document.body.classList.add('clean');
    }

    buildStateButtons();
    renderState(findState(readInitialStateId()));
    fitStage();

    window.addEventListener('resize', fitStage);
    window.addEventListener('hashchange', function () {
      renderState(findState(window.location.hash.replace(/^#/, '')));
    });
  }

  init();
})();
