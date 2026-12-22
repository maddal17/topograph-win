(function () {
  'use strict';

  const CHUNK_SIZE = 150;
  const searchEl = document.getElementById('jv-search');
  const matchCountEl = document.getElementById('jv-match-count');
  const viewTreeBtn = document.getElementById('jv-view-tree');
  const viewTableBtn = document.getElementById('jv-view-table');
  const btnFormat = document.getElementById('jv-btn-format');
  const btnMinify = document.getElementById('jv-btn-minify');
  const btnSort = document.getElementById('jv-btn-sort');
  const btnConvert = document.getElementById('jv-btn-convert');
  const badgeEl = document.getElementById('jv-badge');
  const metaEl = document.getElementById('jv-meta');
  const errorEl = document.getElementById('jv-error');
  const httpBarEl = document.getElementById('jv-http-bar');
  const contentEl = document.getElementById('jv-content');

  const state = {
    rawSource: '',
    flavor: 'json',
    docIdentity: '',
    parsedData: undefined,
    httpCards: [],
    viewMode: 'tree', // 'tree' | 'table'
    defaultOpenDepth: 2,
    searchQuery: '',
    hideNonJSONLogs: false,
    sortCol: null,
    sortAsc: true,
    matchCount: 0,
    nodeCount: 0
  };

  function postMessage(name, payload) {
    try {
      if (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers[name]) {
        window.webkit.messageHandlers[name].postMessage(payload);
        return;
      }
    } catch (_) {}
    try {
      if (window.chrome && window.chrome.webview) {
        window.chrome.webview.postMessage({ type: name, payload });
        return;
      }
    } catch (_) {}
    try {
      if (window.TopographAndroid && typeof window.TopographAndroid[name] === 'function') {
        window.TopographAndroid[name](JSON.stringify(payload));
      }
    } catch (_) {}
  }

  // MARK: - Parsers for Relaxed JSON, JSONL, HTTP/REST, TOML, INI, YAML

  function stripCommentsAndTrailingCommas(text) {
    let out = '';
    let i = 0;
    let inStr = null;
    while (i < text.length) {
      const ch = text[i];
      const next = text[i + 1];
      if (inStr) {
        out += ch;
        if (ch === '\\' && i + 1 < text.length) {
          out += text[i + 1];
          i += 2;
          continue;
        }
        if (ch === inStr) inStr = null;
        i += 1;
        continue;
      }
      if (ch === '"' || ch === "'") {
        inStr = ch;
        out += ch;
        i += 1;
        continue;
      }
      if (ch === '/' && next === '/') {
        while (i < text.length && text[i] !== '\n') i += 1;
        continue;
      }
      if (ch === '/' && next === '*') {
        i += 2;
        while (i < text.length) {
          if (text[i] === '*' && text[i + 1] === '/') { i += 2; break; }
          if (text[i] === '\n') out += '\n';
          i += 1;
        }
        continue;
      }
      out += ch;
      i += 1;
    }
    return out.replace(/,(\s*[}\]])/g, '$1');
  }

  function parseRelaxedJSON(text, allowJSON5) {
    const cleaned = stripCommentsAndTrailingCommas(text);
    try {
      return JSON.parse(cleaned);
    } catch (firstErr) {
      if (!allowJSON5) throw firstErr;
      // Convert single-quoted strings & simple unquoted keys for JSON5
      let fixed = cleaned.replace(/'((?:\\.|[^'\\])*)'/g, (_, inner) => {
        return JSON.stringify(inner.replace(/\\'/g, "'"));
      });
      fixed = fixed.replace(/([{,]\s*)([A-Za-z_$][A-Za-z0-9_$]*)(\s*:)/g, '$1"$2"$3');
      return JSON.parse(fixed);
    }
  }

  function parseJSONLines(text) {
    const lines = text.replace(/\r\n/g, '\n').replace(/\r/g, '\n').split('\n');
    const items = [];
    let nonJSONCount = 0;
    for (let idx = 0; idx < lines.length; idx += 1) {
      const trimmed = lines[idx].trim();
      if (!trimmed) continue;
      if (trimmed.startsWith('{') || trimmed.startsWith('[')) {
        try {
          items.push(JSON.parse(trimmed));
        } catch (err) {
          const lineErr = new Error(`Line ${idx + 1}: ${err.message}`);
          lineErr.line = idx + 1;
          throw lineErr;
        }
      } else {
        nonJSONCount += 1;
        if (!state.hideNonJSONLogs) {
          items.push({ _line: idx + 1, _raw: trimmed });
        }
      }
    }
    return { items, nonJSONCount };
  }

  function parseScalarTOML(raw) {
    const v = raw.trim();
    if (!v) return '';
    if (v === 'true') return true;
    if (v === 'false') return false;
    if ((v.startsWith('"') && v.endsWith('"')) || (v.startsWith("'") && v.endsWith("'"))) {
      return v.slice(1, -1);
    }
    if (/^-?\d+(?:\.\d+)?$/.test(v)) return Number(v);
    if (v.startsWith('[') && v.endsWith(']')) {
      try { return parseRelaxedJSON(v, true); } catch (_) { return v; }
    }
    if (v.startsWith('{') && v.endsWith('}')) {
      try { return parseRelaxedJSON(v, true); } catch (_) { return v; }
    }
    return v;
  }

  function parseTOMLorINI(text, isTOML) {
    const root = {};
    let cursor = root;
    const lines = text.replace(/\r\n/g, '\n').replace(/\r/g, '\n').split('\n');
    for (let i = 0; i < lines.length; i += 1) {
      const trimmed = lines[i].trim();
      if (!trimmed || trimmed.startsWith('#') || (!isTOML && trimmed.startsWith(';'))) continue;

      const arrMatch = isTOML && trimmed.match(/^\[\[([^\]]+)\]\]$/);
      if (arrMatch) {
        const path = arrMatch[1].split('.').map((p) => p.trim().replace(/^["']|["']$/g, ''));
        let target = root;
        for (let k = 0; k < path.length - 1; k += 1) {
          if (!target[path[k]] || typeof target[path[k]] !== 'object') target[path[k]] = {};
          target = target[path[k]];
        }
        const lastKey = path[path.length - 1];
        if (!Array.isArray(target[lastKey])) target[lastKey] = [];
        const obj = {};
        target[lastKey].push(obj);
        cursor = obj;
        continue;
      }

      const secMatch = trimmed.match(/^\[([^\]]+)\]$/);
      if (secMatch) {
        const path = secMatch[1].split('.').map((p) => p.trim().replace(/^["']|["']$/g, ''));
        let target = root;
        for (const p of path) {
          if (!target[p] || typeof target[p] !== 'object') target[p] = {};
          target = target[p];
        }
        cursor = target;
        continue;
      }

      const eqIdx = trimmed.indexOf('=');
      if (eqIdx > 0) {
        const k = trimmed.slice(0, eqIdx).trim().replace(/^["']|["']$/g, '');
        let v = trimmed.slice(eqIdx + 1).trim();
        // Strip inline comments outside quotes
        if (v && !v.startsWith('"') && !v.startsWith("'")) {
          const hashIdx = v.indexOf(' #');
          if (hashIdx >= 0) v = v.slice(0, hashIdx).trim();
        }
        cursor[k] = parseScalarTOML(v);
      }
    }
    return root;
  }

  function parseHTTPRequests(text) {
    const vars = {};
    const lines = text.replace(/\r\n/g, '\n').replace(/\r/g, '\n').split('\n');
    const sections = [];
    let current = null;

    function pushCurrent() {
      if (current && (current.url || current.headers.length > 0 || current.rawBody.trim())) {
        sections.push(current);
      }
      current = null;
    }

    for (let i = 0; i < lines.length; i += 1) {
      const line = lines[i];
      const trimmed = line.trim();

      if (trimmed.startsWith('###')) {
        pushCurrent();
        current = { title: trimmed.replace(/^#+\s*/, '').trim() || `Request ${sections.length + 1}`, method: 'GET', url: '', headers: [], rawBody: '', bodyLine: i + 1, inBody: false };
        continue;
      }

      if (!current && trimmed.startsWith('@')) {
        const eq = trimmed.indexOf('=');
        if (eq > 1) vars[trimmed.slice(1, eq).trim()] = trimmed.slice(eq + 1).trim();
        continue;
      }

      if (!current) {
        if (!trimmed || trimmed.startsWith('//') || trimmed.startsWith('#')) continue;
        current = { title: `Request ${sections.length + 1}`, method: 'GET', url: '', headers: [], rawBody: '', bodyLine: i + 1, inBody: false };
      }

      if (!current.url) {
        const vm = trimmed.match(/^(GET|POST|PUT|PATCH|DELETE|HEAD|OPTIONS)\s+(.+)$/i);
        if (vm) {
          current.method = vm[1].toUpperCase();
          current.url = vm[2].trim();
          continue;
        }
        if (trimmed.startsWith('@')) {
          const eq = trimmed.indexOf('=');
          if (eq > 1) vars[trimmed.slice(1, eq).trim()] = trimmed.slice(eq + 1).trim();
          continue;
        }
      }

      if (!current.inBody) {
        if (!trimmed) {
          if (current.url) {
            current.inBody = true;
            current.bodyLine = i + 2;
          }
          continue;
        }
        const colon = trimmed.indexOf(':');
        if (colon > 0 && !trimmed.startsWith('{') && !trimmed.startsWith('[')) {
          current.headers.push({ key: trimmed.slice(0, colon).trim(), value: trimmed.slice(colon + 1).trim() });
          continue;
        }
        current.inBody = true;
        current.bodyLine = i + 1;
      }

      current.rawBody += (current.rawBody ? '\n' : '') + line;
    }
    pushCurrent();

    const cards = sections.map((sec) => {
      let bodyJSON;
      let bodyError = null;
      const bodyTrim = sec.rawBody.trim();
      if (bodyTrim && (bodyTrim.startsWith('{') || bodyTrim.startsWith('['))) {
        try {
          const subst = bodyTrim.replace(/\{\{([^}]+)\}\}/g, (_, k) => vars[k.trim()] || `"{{${k.trim()}}}"`);
          bodyJSON = parseRelaxedJSON(subst, true);
        } catch (err) {
          bodyError = err.message;
        }
      }
      return { ...sec, bodyJSON, bodyError };
    });

    return { vars, cards };
  }

  function countNodes(val, limit) {
    let count = 0;
    const stack = [val];
    while (stack.length && count < limit) {
      const cur = stack.pop();
      count += 1;
      if (cur && typeof cur === 'object') {
        const vals = Array.isArray(cur) ? cur : Object.values(cur);
        for (let i = 0; i < vals.length; i += 1) stack.push(vals[i]);
      }
    }
    return count;
  }

  function sortObjectKeysDeep(val) {
    if (Array.isArray(val)) return val.map(sortObjectKeysDeep);
    if (val && typeof val === 'object') {
      const sorted = {};
      for (const k of Object.keys(val).sort((a, b) => a.localeCompare(b))) {
        sorted[k] = sortObjectKeysDeep(val[k]);
      }
      return sorted;
    }
    return val;
  }

  // MARK: - Rendering (Tree, Table, HTTP Cards)

  function matchesSearch(key, val, path, needle) {
    if (!needle) return false;
    if (key !== null && String(key).toLowerCase().includes(needle)) return true;
    if (path && path.toLowerCase().includes(needle)) return true;
    if (val === null || typeof val !== 'object') {
      return String(val).toLowerCase().includes(needle);
    }
    return false;
  }

  function renderScalar(val) {
    const span = document.createElement('span');
    if (val === null || val === undefined) {
      span.className = 'null';
      span.textContent = 'null';
    } else if (typeof val === 'string') {
      span.className = 'str';
      span.textContent = '"' + val + '"';
    } else if (typeof val === 'number') {
      span.className = 'num';
      span.textContent = String(val);
    } else if (typeof val === 'boolean') {
      span.className = 'bool';
      span.textContent = String(val);
    } else {
      span.textContent = String(val);
    }
    span.title = 'Click to copy value';
    span.addEventListener('click', () => {
      postMessage('jsonDataCopyText', { text: typeof val === 'string' ? val : JSON.stringify(val), label: 'value' });
    });
    return span;
  }

  function renderTreeNode(key, val, path, depth) {
    const container = document.createElement('div');
    const isObj = val !== null && typeof val === 'object';
    const isArr = Array.isArray(val);
    const isHit = matchesSearch(key, val, path, state.searchQuery);
    if (isHit) state.matchCount += 1;

    const row = document.createElement('div');
    row.className = 'node-row' + (isHit ? ' matched' : '');

    const toggle = document.createElement('span');
    toggle.className = 'toggle';
    row.appendChild(toggle);

    if (key !== null) {
      const keyEl = document.createElement('span');
      keyEl.className = 'key';
      keyEl.textContent = key + ':';
      keyEl.title = 'Click to copy JSONPath: ' + path;
      keyEl.addEventListener('click', () => {
        postMessage('jsonDataCopyText', { text: path, label: 'JSONPath' });
      });
      row.appendChild(keyEl);
    }

    if (!isObj) {
      toggle.textContent = '·';
      row.appendChild(renderScalar(val));
      container.appendChild(row);
      return container;
    }

    const entries = isArr
      ? val.map((v, idx) => [String(idx), v])
      : Object.entries(val);
    const badge = document.createElement('span');
    badge.className = 'badge';
    badge.textContent = isArr ? `[${entries.length}]` : `{${entries.length}}`;
    row.appendChild(badge);
    container.appendChild(row);

    let expanded = depth < state.defaultOpenDepth || (state.searchQuery.length > 0 && depth < 6);
    let renderedCount = 0;
    const childrenEl = document.createElement('div');
    childrenEl.className = 'children';
    childrenEl.style.display = expanded ? 'block' : 'none';
    container.appendChild(childrenEl);

    function renderNextChunk() {
      const oldMore = childrenEl.querySelector(':scope > .more-btn');
      if (oldMore) oldMore.remove();
      const end = Math.min(entries.length, renderedCount + CHUNK_SIZE);
      for (let i = renderedCount; i < end; i += 1) {
        const [ek, ev] = entries[i];
        const childPath = isArr ? `${path}[${ek}]` : (path === '$' ? `$.${ek}` : `${path}.${ek}`);
        childrenEl.appendChild(renderTreeNode(ek, ev, childPath, depth + 1));
      }
      renderedCount = end;
      if (renderedCount < entries.length) {
        const more = document.createElement('button');
        more.type = 'button';
        more.className = 'more-btn';
        more.textContent = `Show next ${Math.min(CHUNK_SIZE, entries.length - renderedCount)} of ${entries.length - renderedCount} remaining…`;
        more.addEventListener('click', renderNextChunk);
        childrenEl.appendChild(more);
      }
    }

    function syncToggle() {
      toggle.textContent = entries.length === 0 ? '·' : (expanded ? '▾' : '▸');
      childrenEl.style.display = expanded ? 'block' : 'none';
      if (expanded && renderedCount === 0 && entries.length > 0) renderNextChunk();
    }

    toggle.addEventListener('click', () => {
      if (entries.length === 0) return;
      expanded = !expanded;
      syncToggle();
    });
    badge.addEventListener('click', () => {
      if (entries.length === 0) return;
      expanded = !expanded;
      syncToggle();
    });

    syncToggle();
    return container;
  }

  function extractTabularRows(data) {
    if (Array.isArray(data) && data.length > 0 && typeof data[0] === 'object' && data[0] !== null) {
      return data;
    }
    if (data && typeof data === 'object' && !Array.isArray(data)) {
      // Single object -> Key/Value table
      return Object.entries(data).map(([k, v]) => ({ key: k, value: v }));
    }
    return [];
  }

  function renderTableView(data) {
    const rawRows = extractTabularRows(data);
    if (rawRows.length === 0) {
      contentEl.innerHTML = '<div style="color:var(--muted);padding:12px;">No tabular rows available for this document. Switch back to Tree view.</div>';
      return;
    }
    const colSet = new Set();
    for (const r of rawRows.slice(0, 200)) {
      if (r && typeof r === 'object') {
        Object.keys(r).forEach((k) => colSet.add(k));
      }
    }
    const cols = [...colSet];
    let rows = rawRows.filter((r) => {
      if (!state.searchQuery) return true;
      return JSON.stringify(r).toLowerCase().includes(state.searchQuery);
    });
    state.matchCount = state.searchQuery ? rows.length : 0;

    if (state.sortCol) {
      rows = [...rows].sort((a, b) => {
        const av = a?.[state.sortCol];
        const bv = b?.[state.sortCol];
        if (av === bv) return 0;
        const as = av === undefined || av === null ? '' : String(av);
        const bs = bv === undefined || bv === null ? '' : String(bv);
        const an = Number(av), bn = Number(bv);
        if (!Number.isNaN(an) && !Number.isNaN(bn) && typeof av === 'number' && typeof bv === 'number') {
          return state.sortAsc ? an - bn : bn - an;
        }
        return state.sortAsc ? as.localeCompare(bs) : bs.localeCompare(as);
      });
    }

    const wrap = document.createElement('div');
    wrap.className = 'jv-table-wrap';
    const table = document.createElement('table');
    table.className = 'jv-table';
    const thead = document.createElement('thead');
    const trHead = document.createElement('tr');
    for (const col of cols) {
      const th = document.createElement('th');
      const arrow = state.sortCol === col ? (state.sortAsc ? ' ▲' : ' ▼') : '';
      th.textContent = col + arrow;
      th.addEventListener('click', () => {
        if (state.sortCol === col) state.sortAsc = !state.sortAsc;
        else { state.sortCol = col; state.sortAsc = true; }
        renderContent();
      });
      trHead.appendChild(th);
    }
    thead.appendChild(trHead);
    table.appendChild(thead);

    const tbody = document.createElement('tbody');
    const limit = Math.min(rows.length, 500);
    for (let i = 0; i < limit; i += 1) {
      const r = rows[i];
      const tr = document.createElement('tr');
      for (const col of cols) {
        const td = document.createElement('td');
        const val = r?.[col];
        if (val === null || val === undefined) {
          td.innerHTML = '<span class="null">null</span>';
        } else if (typeof val === 'object') {
          td.textContent = JSON.stringify(val);
          td.style.color = 'var(--muted)';
        } else {
          td.textContent = String(val);
          if (typeof val === 'number') td.className = 'num';
          else if (typeof val === 'boolean') td.className = 'bool';
        }
        td.title = typeof val === 'string' ? val : JSON.stringify(val);
        td.addEventListener('click', () => {
          postMessage('jsonDataCopyText', { text: typeof val === 'string' ? val : JSON.stringify(val), label: col });
        });
        tr.appendChild(td);
      }
      tbody.appendChild(tr);
    }
    table.appendChild(tbody);
    wrap.appendChild(table);
    contentEl.appendChild(wrap);
  }

  function renderHTTPCards() {
    for (const card of state.httpCards) {
      if (state.searchQuery) {
        const hay = `${card.title} ${card.method} ${card.url} ${card.rawBody}`.toLowerCase();
        if (!hay.includes(state.searchQuery)) continue;
        state.matchCount += 1;
      }
      const el = document.createElement('div');
      el.className = 'http-card';
      const head = document.createElement('div');
      head.className = 'http-card-head';
      const methodCls = ['GET', 'POST', 'PUT', 'PATCH', 'DELETE'].includes(card.method) ? card.method : 'DEFAULT';
      head.innerHTML = `
        <span class="http-method http-method-${methodCls}">${escapeHTML(card.method)}</span>
        <span class="http-url">${escapeHTML(card.url || '(no URL)')}</span>
        <span class="http-title">${escapeHTML(card.title)}</span>
      `;
      if (card.bodyJSON !== undefined) {
        const copyBtn = document.createElement('button');
        copyBtn.className = 'jv-btn';
        copyBtn.textContent = 'Copy JSON';
        copyBtn.addEventListener('click', () => {
          postMessage('jsonDataCopyText', { text: JSON.stringify(card.bodyJSON, null, 2), label: 'JSON body' });
        });
        head.appendChild(copyBtn);
      }
      el.appendChild(head);

      if (card.headers.length > 0) {
        const hdrs = document.createElement('div');
        hdrs.className = 'http-headers';
        for (const h of card.headers) {
          const row = document.createElement('div');
          row.className = 'http-header-row';
          row.innerHTML = `<span class="key">${escapeHTML(h.key)}:</span><span>${escapeHTML(h.value)}</span>`;
          hdrs.appendChild(row);
        }
        el.appendChild(hdrs);
      }

      if (card.bodyJSON !== undefined) {
        const body = document.createElement('div');
        body.className = 'http-body';
        body.appendChild(renderTreeNode(null, card.bodyJSON, '$', 0));
        el.appendChild(body);
      } else if (card.bodyError) {
        const body = document.createElement('div');
        body.className = 'http-body';
        body.style.color = '#f87171';
        body.textContent = `Embedded JSON error: ${card.bodyError}`;
        el.appendChild(body);
      } else if (card.rawBody.trim()) {
        const pre = document.createElement('pre');
        pre.className = 'http-body';
        pre.style.margin = '0';
        pre.textContent = card.rawBody.trim();
        el.appendChild(pre);
      }
      contentEl.appendChild(el);
    }
  }

  function escapeHTML(s) {
    return String(s || '').replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;');
  }

  function renderContent() {
    contentEl.innerHTML = '';
    state.matchCount = 0;

    if (state.flavor === 'http') {
      renderHTTPCards();
    } else if (state.parsedData !== undefined) {
      if (state.viewMode === 'table') {
        renderTableView(state.parsedData);
      } else {
        contentEl.appendChild(renderTreeNode(null, state.parsedData, '$', 0));
      }
    }

    matchCountEl.textContent = state.searchQuery ? `${state.matchCount}` : '';
  }

  function syncToolbar() {
    badgeEl.textContent = state.flavor.toUpperCase();
    viewTreeBtn.classList.toggle('active', state.viewMode === 'tree');
    viewTableBtn.classList.toggle('active', state.viewMode === 'table');
    const isYAML = state.flavor === 'yaml';
    btnConvert.textContent = isYAML ? '→ JSON' : '→ YAML';
    const showJSONTools = ['json', 'jsonc', 'json5', 'yaml'].includes(state.flavor);
    btnFormat.classList.toggle('jv-hidden', !['json', 'jsonc', 'json5'].includes(state.flavor));
    btnMinify.classList.toggle('jv-hidden', !['json', 'jsonc', 'json5'].includes(state.flavor));
    btnSort.classList.toggle('jv-hidden', !showJSONTools);
    btnConvert.classList.toggle('jv-hidden', !showJSONTools);
    viewTreeBtn.parentElement.classList.toggle('jv-hidden', state.flavor === 'http');
  }

  function parseAndRender(source, flavor, docId) {
    const t0 = performance.now();
    state.rawSource = String(source || '');
    state.flavor = (flavor || 'json').toLowerCase();
    state.docIdentity = docId || '';
    errorEl.classList.add('jv-hidden');
    httpBarEl.classList.add('jv-hidden');
    contentEl.innerHTML = '';

    const trimmed = state.rawSource.trim();
    if (!trimmed) {
      metaEl.textContent = 'Empty document';
      syncToolbar();
      return;
    }

    try {
      let nodeCount = 0;
      if (state.flavor === 'http') {
        const res = parseHTTPRequests(state.rawSource);
        state.httpCards = res.cards;
        state.parsedData = res.cards;
        nodeCount = res.cards.length;
        metaEl.textContent = `HTTP / REST • ${res.cards.length} requests • Click any key to copy JSONPath`;
      } else if (state.flavor === 'yaml') {
        const docs = window.jsyaml.loadAll(state.rawSource);
        state.parsedData = docs.length === 1 ? docs[0] : docs;
        nodeCount = countNodes(state.parsedData, 10000);
        metaEl.textContent = `YAML • ${nodeCount >= 10000 ? '10,000+' : nodeCount} nodes • Click key for JSONPath`;
      } else if (state.flavor === 'jsonl') {
        const res = parseJSONLines(state.rawSource);
        state.parsedData = res.items;
        nodeCount = res.items.length;
        metaEl.textContent = `JSON Lines • ${res.items.length} records${res.nonJSONCount ? ` (${res.nonJSONCount} raw log lines)` : ''}`;
        if (res.nonJSONCount > 0) {
          httpBarEl.classList.remove('jv-hidden');
          httpBarEl.innerHTML = '';
          const lbl = document.createElement('label');
          lbl.style.cursor = 'pointer';
          const chk = document.createElement('input');
          chk.type = 'checkbox';
          chk.checked = state.hideNonJSONLogs;
          chk.addEventListener('change', () => {
            state.hideNonJSONLogs = chk.checked;
            parseAndRender(state.rawSource, state.flavor, state.docIdentity);
          });
          lbl.appendChild(chk);
          lbl.appendChild(document.createTextNode(' Hide non-JSON log lines'));
          httpBarEl.appendChild(lbl);
        }
      } else if (state.flavor === 'toml' || state.flavor === 'ini') {
        state.parsedData = parseTOMLorINI(state.rawSource, state.flavor === 'toml');
        nodeCount = countNodes(state.parsedData, 10000);
        metaEl.textContent = `${state.flavor.toUpperCase()} • ${nodeCount} nodes`;
      } else {
        state.parsedData = parseRelaxedJSON(state.rawSource, state.flavor === 'json5');
        nodeCount = countNodes(state.parsedData, 10000);
        metaEl.textContent = `${state.flavor.toUpperCase()} • ${nodeCount >= 10000 ? '10,000+' : nodeCount} nodes • Click key for JSONPath or value to copy`;
      }

      state.nodeCount = nodeCount;
      syncToolbar();
      renderContent();
      postMessage('jsonDataRendered', {
        flavor: state.flavor,
        nodeCount,
        durationMs: Math.max(1, Math.round(performance.now() - t0))
      });
    } catch (err) {
      const msg = err && err.message ? err.message : String(err);
      const line = (err && (err.line || (err.mark && typeof err.mark.line === 'number' ? err.mark.line + 1 : 1))) || 1;
      errorEl.textContent = `Parse Error (line ${line}):\n${msg}`;
      errorEl.classList.remove('jv-hidden');
      metaEl.textContent = `Invalid ${state.flavor.toUpperCase()}`;
      syncToolbar();
      postMessage('jsonDataError', { line, message: msg });
    }
  }

  function applyTransform(action) {
    try {
      if (action === 'format') {
        const parsed = parseRelaxedJSON(state.rawSource, state.flavor === 'json5');
        const next = JSON.stringify(parsed, null, 2) + '\n';
        postMessage('jsonDataCodeChanged', { code: next, action: 'format' });
      } else if (action === 'minify') {
        const parsed = parseRelaxedJSON(state.rawSource, state.flavor === 'json5');
        const next = JSON.stringify(parsed);
        postMessage('jsonDataCodeChanged', { code: next, action: 'minify' });
      } else if (action === 'sortKeys') {
        const sorted = sortObjectKeysDeep(state.parsedData);
        const next = state.flavor === 'yaml'
          ? window.jsyaml.dump(sorted, { noRefs: true, lineWidth: 120 })
          : JSON.stringify(sorted, null, 2) + '\n';
        postMessage('jsonDataCodeChanged', { code: next, action: 'sortKeys' });
      } else if (action === 'convertFormat') {
        if (state.flavor === 'yaml') {
          const next = JSON.stringify(state.parsedData, null, 2) + '\n';
          postMessage('jsonDataCodeChanged', { code: next, action: 'convertToJSON' });
        } else {
          const next = window.jsyaml.dump(state.parsedData, { noRefs: true, lineWidth: 120 });
          postMessage('jsonDataCodeChanged', { code: next, action: 'convertToYAML' });
        }
      } else if (action === 'expandAll') {
        state.defaultOpenDepth = 8;
        renderContent();
      } else if (action === 'collapseAll') {
        state.defaultOpenDepth = 1;
        renderContent();
      } else if (action === 'setViewMode' && arguments[1]) {
        state.viewMode = arguments[1];
        syncToolbar();
        renderContent();
      }
    } catch (err) {
      postMessage('jsonDataError', { line: 1, message: err && err.message ? err.message : String(err) });
    }
  }

  // Event listeners
  searchEl.addEventListener('input', () => {
    state.searchQuery = searchEl.value.trim().toLowerCase();
    renderContent();
  });
  viewTreeBtn.addEventListener('click', () => { state.viewMode = 'tree'; syncToolbar(); renderContent(); });
  viewTableBtn.addEventListener('click', () => { state.viewMode = 'table'; syncToolbar(); renderContent(); });
  document.querySelectorAll('.jv-depth-btn').forEach((btn) => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.jv-depth-btn').forEach((b) => b.classList.remove('active'));
      btn.classList.add('active');
      state.defaultOpenDepth = Number(btn.dataset.depth) || 2;
      renderContent();
    });
  });
  btnFormat.addEventListener('click', () => applyTransform('format'));
  btnMinify.addEventListener('click', () => applyTransform('minify'));
  btnSort.addEventListener('click', () => applyTransform('sortKeys'));
  btnConvert.addEventListener('click', () => applyTransform('convertFormat'));

  // Host Public API
  window.importJSONData = function (source, flavor, docId) {
    parseAndRender(source, flavor, docId);
  };
  window.runJSONDataAction = function (action, arg) {
    applyTransform(action, arg);
  };
  window.setBackdrop = function (mode) {
    document.body.setAttribute('data-backdrop', (mode || 'grid').toLowerCase());
  };
  window.setZoomPercent = function (pct) {
    const clamped = Math.max(70, Math.min(200, Number(pct) || 100));
    document.body.style.fontSize = (12.5 * clamped / 100).toFixed(1) + 'px';
  };
  window.jsonViewerInspectState = function () {
    return JSON.stringify({
      flavor: state.flavor,
      viewMode: state.viewMode,
      nodeCount: state.nodeCount,
      hasContent: contentEl.children.length > 0,
      hasError: !errorEl.classList.contains('jv-hidden'),
      httpCardCount: state.httpCards.length
    });
  };
})();
