(function () {
  'use strict';

  const SVG_NS = 'http://www.w3.org/2000/svg';

  const STENCILS = [
    {
      section: 'General',
      items: [
        { id: 'rect', label: 'Rectangle', width: 140, height: 64, value: 'Rectangle', style: 'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#475569;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'rounded', label: 'Rounded Box', width: 150, height: 64, value: 'Process Step', style: 'rounded=1;arcSize=14;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#334155;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;' },
        { id: 'pill', label: 'Start / End', width: 136, height: 48, value: 'Start', style: 'rounded=1;arcSize=50;whiteSpace=wrap;html=1;fillColor=#ecfdf5;strokeColor=#16a34a;strokeWidth=1.5;fontSize=13;fontColor=#065f46;fontStyle=1;' },
        { id: 'ellipse', label: 'Circle / Node', width: 92, height: 92, value: 'State', style: 'ellipse;whiteSpace=wrap;html=1;fillColor=#f5f3ff;strokeColor=#7c3aed;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'text', label: 'Text', width: 140, height: 34, value: 'Text Label', style: 'text;html=1;fillColor=none;strokeColor=none;fontSize=15;fontColor=#0f172a;align=left;' },
        { id: 'callout', label: 'Callout', width: 164, height: 84, value: 'Annotation...', style: 'shape=callout;whiteSpace=wrap;html=1;fillColor=#eff6ff;strokeColor=#2563eb;strokeWidth=1.5;fontSize=12;fontColor=#1e3a8a;' },
        { id: 'sticky', label: 'Sticky Note', width: 156, height: 112, value: 'Key note...', style: 'shape=note;whiteSpace=wrap;html=1;fillColor=#fef9c3;strokeColor=#ca8a04;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#1e293b;align=left;verticalAlign=top;' },
        { id: 'container', label: 'Container', width: 340, height: 220, value: 'Subsystem Boundary', style: 'swimlane;container=1;startSize=28;rounded=1;arcSize=8;fillColor=#f8fafc;strokeColor=#94a3b8;strokeWidth=1.5;dashed=1;fontSize=13;fontColor=#334155;fontStyle=1;' }
      ]
    },
    {
      section: 'Flowchart & Data',
      items: [
        { id: 'diamond', label: 'Decision', width: 124, height: 86, value: 'Valid?', style: 'rhombus;whiteSpace=wrap;html=1;fillColor=#fffbeb;strokeColor=#d97706;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'process', label: 'Subprocess', width: 152, height: 66, value: 'Subprocess', style: 'shape=process;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#475569;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'parallelogram', label: 'Input / Out', width: 150, height: 62, value: 'Payload', style: 'shape=parallelogram;whiteSpace=wrap;html=1;fillColor=#f1f5f9;strokeColor=#475569;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'hexagon', label: 'Preparation', width: 148, height: 74, value: 'Prepare', style: 'shape=hexagon;whiteSpace=wrap;html=1;fillColor=#f0f9ff;strokeColor=#0284c7;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'step', label: 'Chevron Step', width: 152, height: 62, value: 'Stage', style: 'shape=step;whiteSpace=wrap;html=1;fillColor=#e0f2fe;strokeColor=#0284c7;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'cylinder', label: 'Database', width: 118, height: 84, value: 'Database', style: 'shape=cylinder3;whiteSpace=wrap;html=1;fillColor=#fffbeb;strokeColor=#d97706;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;' },
        { id: 'document', label: 'Document', width: 136, height: 76, value: 'Specification', style: 'shape=document;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#475569;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'card', label: 'Card / Ticket', width: 146, height: 72, value: 'Work Item', style: 'shape=card;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#475569;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'cloud', label: 'Cloud', width: 156, height: 88, value: 'Cloud', style: 'ellipse;shape=cloud;whiteSpace=wrap;html=1;fillColor=#f0f9ff;strokeColor=#0284c7;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' },
        { id: 'cube', label: '3D Node / VM', width: 138, height: 82, value: 'Compute Node', style: 'shape=cube;whiteSpace=wrap;html=1;fillColor=#f8fafc;strokeColor=#475569;strokeWidth=1.5;fontSize=13;fontColor=#0f172a;' }
      ]
    },
    {
      section: 'UML & Architecture',
      items: [
        { id: 'uml-actor', label: 'Actor / User', width: 54, height: 84, value: 'User', style: 'shape=umlActor;verticalLabelPosition=bottom;verticalAlign=top;html=1;fillColor=#f8fafc;strokeColor=#334155;strokeWidth=1.5;fontSize=12;fontColor=#0f172a;' },
        { id: 'arch-user', label: 'Client / User', width: 138, height: 64, value: 'Client User', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#f8fafc;strokeColor=#475569;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=user;' },
        { id: 'arch-mobile', label: 'Mobile App', width: 152, height: 66, value: 'Mobile App', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#eff6ff;strokeColor=#2563eb;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=mobile;' },
        { id: 'arch-web', label: 'Web Browser', width: 156, height: 66, value: 'Web Client', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#eff6ff;strokeColor=#2563eb;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=browser;' },
        { id: 'arch-gateway', label: 'API Gateway', width: 164, height: 68, value: 'API Gateway', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#f5f3ff;strokeColor=#7c3aed;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=gateway;' },
        { id: 'arch-service', label: 'Service', width: 158, height: 68, value: 'Microservice', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#ecfdf5;strokeColor=#16a34a;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=service;' },
        { id: 'arch-db', label: 'DB Store', width: 152, height: 76, value: 'PostgreSQL', style: 'shape=cylinder3;whiteSpace=wrap;html=1;fillColor=#fffbeb;strokeColor=#d97706;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=database;' },
        { id: 'arch-queue', label: 'Queue / Kafka', width: 160, height: 66, value: 'Event Bus', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#f1f5f9;strokeColor=#475569;strokeWidth=1.5;dashed=1;fontSize=13;fontColor=#0f172a;topographIcon=queue;' },
        { id: 'arch-cache', label: 'Cache / Redis', width: 152, height: 66, value: 'Redis Cache', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#fef2f2;strokeColor=#dc2626;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=cache;' },
        { id: 'arch-lb', label: 'Load Balancer', width: 158, height: 66, value: 'Load Balancer', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#f0f9ff;strokeColor=#0369a1;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=lb;' },
        { id: 'arch-auth', label: 'Auth / IAM', width: 154, height: 66, value: 'Auth Service', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#fdf2f8;strokeColor=#db2777;strokeWidth=1.5;shadow=1;fontSize=13;fontColor=#0f172a;topographIcon=shield;' },
        { id: 'arch-ext', label: 'External API', width: 156, height: 66, value: 'External System', style: 'rounded=1;arcSize=12;whiteSpace=wrap;html=1;fillColor=#f8fafc;strokeColor=#64748b;strokeWidth=1.5;dashed=1;fontSize=13;fontColor=#0f172a;topographIcon=external;' }
      ]
    }
  ];

  const FILL_SWATCHES = ['none', '#ffffff', '#f8fafc', '#e0f2fe', '#dcfce7', '#fef3c7', '#fef08a', '#fee2e2', '#ede9fe', '#1e293b'];
  const STROKE_SWATCHES = ['none', '#0f172a', '#475569', '#0284c7', '#16a34a', '#d97706', '#dc2626', '#7c3aed', '#db2777'];

  const THEME_PRESETS = {
    minimal: {
      fillColor: '#ffffff', gradientColor: null, strokeColor: '#475569', strokeWidth: '1.5',
      fontColor: '#0f172a', shadow: '0', edgeStroke: '#475569'
    },
    sky: {
      fillColor: '#eff6ff', gradientColor: '#dbeafe', strokeColor: '#2563eb', strokeWidth: '1.5',
      fontColor: '#1e3a8a', shadow: '1', edgeStroke: '#2563eb'
    },
    warm: {
      fillColor: '#fffbeb', gradientColor: '#fef3c7', strokeColor: '#d97706', strokeWidth: '1.5',
      fontColor: '#78350f', shadow: '1', edgeStroke: '#b45309'
    },
    monochrome: {
      fillColor: '#f8fafc', gradientColor: null, strokeColor: '#0f172a', strokeWidth: '1.5',
      fontColor: '#0f172a', shadow: '0', edgeStroke: '#0f172a'
    }
  };

  const ICON_PATHS = {
    user: '<circle cx="12" cy="8" r="3.5" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="M5 19c0-3.3 3.1-5.5 7-5.5s7 2.2 7 5.5" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"/>',
    mobile: '<rect x="7" y="3" width="10" height="18" rx="2" fill="none" stroke="currentColor" stroke-width="1.8"/><circle cx="12" cy="17.5" r="0.9" fill="currentColor"/>',
    browser: '<rect x="3" y="4" width="18" height="16" rx="2" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="M3 8.5h18" stroke="currentColor" stroke-width="1.6"/>',
    gateway: '<path d="M4 12h4l2-5 4 10 2-5h4" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>',
    service: '<rect x="5" y="5" width="14" height="14" rx="3" fill="none" stroke="currentColor" stroke-width="1.8"/><circle cx="12" cy="12" r="2.6" fill="none" stroke="currentColor" stroke-width="1.6"/>',
    database: '<ellipse cx="12" cy="6.5" rx="7" ry="2.6" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="M5 6.5v11c0 1.4 3.1 2.6 7 2.6s7-1.2 7-2.6v-11" fill="none" stroke="currentColor" stroke-width="1.8"/>',
    queue: '<rect x="3" y="7" width="18" height="10" rx="2" fill="none" stroke="currentColor" stroke-width="1.8"/><path d="M8 7v10M12 7v10M16 7v10" stroke="currentColor" stroke-width="1.5"/>',
    cache: '<path d="M13 3L5 13h6l-1 8 9-11h-6l0-7z" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round"/>',
    lb: '<circle cx="6" cy="12" r="2.2" fill="none" stroke="currentColor" stroke-width="1.7"/><circle cx="18" cy="6.5" r="2.2" fill="none" stroke="currentColor" stroke-width="1.7"/><circle cx="18" cy="17.5" r="2.2" fill="none" stroke="currentColor" stroke-width="1.7"/><path d="M8.2 11l7.8-4M8.2 13l7.8 4" stroke="currentColor" stroke-width="1.6"/>',
    shield: '<path d="M12 3l7 3v5c0 4.5-3 8.2-7 9.8C8 19.2 5 15.5 5 11V6l7-3z" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linejoin="round"/>',
    external: '<path d="M14 4h6v6M10 14L20 4M18 13v5a2 2 0 01-2 2H6a2 2 0 01-2-2V8a2 2 0 012-2h5" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"/>'
  };

  // DOM References
  const paletteEl = document.getElementById('wb-palette');
  const paletteSectionsEl = document.getElementById('wb-palette-sections');
  const paletteSearchEl = document.getElementById('wb-palette-search');
  const paletteCollapseBtn = document.getElementById('wb-palette-collapse');
  const paletteExpandBtn = document.getElementById('wb-palette-expand');
  const stylebarEl = document.getElementById('wb-stylebar');
  const fillControlsEl = document.getElementById('wb-fill-controls');
  const fillSwatchesEl = document.getElementById('wb-fill-swatches');
  const strokeSwatchesEl = document.getElementById('wb-stroke-swatches');
  const strokeWidthSel = document.getElementById('wb-stroke-width');
  const dashedBtn = document.getElementById('wb-dashed-btn');
  const edgeControlsEl = document.getElementById('wb-edge-controls');
  const edgeRouteSel = document.getElementById('wb-edge-route');
  const edgeArrowsSel = document.getElementById('wb-edge-arrows');
  const fontSizeSel = document.getElementById('wb-font-size');
  const editTextBtn = document.getElementById('wb-edit-text-btn');
  const snapBtn = document.getElementById('wb-snap');
  const svgEl = document.getElementById('wb-svg');
  const defsEl = document.getElementById('wb-defs');
  const viewportEl = document.getElementById('wb-viewport');
  const pageLayer = document.getElementById('wb-layer-page');
  const itemsLayer = document.getElementById('wb-layer-items');
  const guidesLayer = document.getElementById('wb-layer-guides');
  const overlayLayer = document.getElementById('wb-layer-overlay');
  const laserLayer = document.getElementById('wb-layer-laser');
  const inlineEditor = document.getElementById('wb-inline-editor');

  // Offscreen text measurement canvas for accurate multiline wrapping
  const measureCanvas = document.createElement('canvas');
  const measureCtx = measureCanvas.getContext('2d');

  // Application State
  const state = {
    docIdentity: '',
    importRevision: 0,
    backdrop: 'grid',
    gridEnabled: true,
    gridSize: 20,
    snapToGrid: true,
    guidesEnabled: true,
    pageView: false,
    pageWidth: 1600,
    pageHeight: 1000,
    tool: 'select',
    panX: 0,
    panY: 0,
    scale: 1,
    nextId: 10,
    cells: [],
    selectedIds: new Set(),
    hoverCellId: null,
    history: [],
    historyIndex: -1,
    clipboard: [],
    interaction: null,
    editingCellId: null,
    lastClick: { cellId: null, x: 0, y: 0, time: 0 },
    emitTimer: null,
    selectionEmitTimer: null,
    suppressEmit: false,
    spaceHeld: false,
    laserStrokes: [],
    laserRaf: null
  };

  function postMessage(name, payload) {
    try {
      if (window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers[name]) {
        window.webkit.messageHandlers[name].postMessage(payload || {});
      } else if (window.chrome && window.chrome.webview) {
        window.chrome.webview.postMessage(JSON.stringify({ type: name, payload: payload || {} }));
      }
    } catch (_) {}
  }

  // Style Helpers
  const FLAG_STYLE_KEYS = new Set([
    'text', 'ellipse', 'rhombus', 'swimlane', 'group',
    'step', 'process', 'card', 'cube', 'hexagon', 'callout', 'umlActor'
  ]);

  function parseStyle(styleStr) {
    const out = {};
    if (!styleStr) return out;
    styleStr.split(';').forEach((part) => {
      const idx = part.indexOf('=');
      if (idx > 0) {
        out[part.slice(0, idx).trim()] = part.slice(idx + 1).trim();
      } else if (part.trim()) {
        out[part.trim()] = '1';
      }
    });
    return out;
  }

  function stringifyStyle(obj) {
    return Object.entries(obj)
      .filter(([, v]) => v !== undefined && v !== null && v !== '')
      .map(([k, v]) => (v === '1' && FLAG_STYLE_KEYS.has(k) ? k : `${k}=${v}`))
      .join(';') + ';';
  }

  function setStyleProp(cell, key, value) {
    const obj = parseStyle(cell.style);
    if (value === undefined || value === null || value === '') {
      delete obj[key];
    } else {
      obj[key] = String(value);
    }
    cell.style = stringifyStyle(obj);
  }

  function decodeLabel(raw) {
    if (!raw) return '';
    let s = String(raw);
    if (s.includes('&lt;') || s.includes('&gt;') || s.includes('&amp;') || s.includes('&#')) {
      const txt = document.createElement('textarea');
      txt.innerHTML = s.replace(/&#xa;/gi, '\n').replace(/&#10;/g, '\n');
      s = txt.value;
    }
    // Convert draw.io HTML line/block breaks cleanly into plain newlines for editing & pure-SVG rendering
    s = s
      .replace(/<br\s*\/?>/gi, '\n')
      .replace(/<\/(div|p|li|h[1-6])>\s*<\1[^>]*>/gi, '\n')
      .replace(/<\/(div|p|li|h[1-6])>/gi, '\n')
      .replace(/<(div|p|li|h[1-6])[^>]*>/gi, '')
      .replace(/<[^>]+>/g, '')
      .replace(/\u00a0/g, ' ')
      .replace(/\r\n/g, '\n')
      .replace(/\n{3,}/g, '\n\n')
      .trimEnd();
    return s;
  }

  function escapeXml(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/\r?\n/g, '&#xa;');
  }

  function makeCellId(prefix) {
    state.nextId += 1;
    return `${prefix}-${state.nextId}`;
  }

  function snapValue(v) {
    if (!state.snapToGrid) return Math.round(v);
    const gs = Math.max(4, state.gridSize || 20);
    return Math.round(v / gs) * gs;
  }

  function cloneCells(cells) {
    return JSON.parse(JSON.stringify(cells));
  }

  function findCell(id) {
    return state.cells.find((c) => c.id === id) || null;
  }

  function pushHistory() {
    const snapshot = cloneCells(state.cells);
    state.history = state.history.slice(0, state.historyIndex + 1);
    state.history.push(snapshot);
    if (state.history.length > 60) {
      state.history.shift();
    } else {
      state.historyIndex += 1;
    }
  }

  function restoreSnapshot(snap) {
    state.cells = cloneCells(snap);
    state.selectedIds = new Set([...state.selectedIds].filter((id) => findCell(id)));
    renderAll();
    updateStyleBar();
    emitSelectionChanged();
    scheduleEmitXML();
  }

  function undo() {
    if (state.historyIndex <= 0) return;
    state.historyIndex -= 1;
    restoreSnapshot(state.history[state.historyIndex]);
  }

  function redo() {
    if (state.historyIndex >= state.history.length - 1) return;
    state.historyIndex += 1;
    restoreSnapshot(state.history[state.historyIndex]);
  }

  // Hierarchy & Coordinate Resolution (supports real draw.io nested parent containers)
  function isEdgeLabelVertex(cell) {
    if (!cell || cell.kind !== 'vertex') return false;
    const st = parseStyle(cell.style);
    if (st.edgeLabel === '1') return true;
    const p = cell.parent ? findCell(cell.parent) : null;
    return Boolean(p && p.kind === 'edge');
  }

  function getParentChainDepth(cell) {
    let depth = 0;
    let cur = cell;
    const seen = new Set();
    while (cur && cur.parent && cur.parent !== '0' && cur.parent !== '1' && !seen.has(cur.parent)) {
      seen.add(cur.parent);
      const p = findCell(cur.parent);
      if (!p) break;
      depth += 1;
      cur = p;
    }
    return depth;
  }

  function getAbsoluteOffset(cell) {
    let ox = 0;
    let oy = 0;
    let cur = cell;
    const seen = new Set();
    while (cur && cur.parent && cur.parent !== '0' && cur.parent !== '1' && !seen.has(cur.parent)) {
      seen.add(cur.parent);
      const p = findCell(cur.parent);
      if (!p || p.kind !== 'vertex') break;
      ox += p.x || 0;
      oy += p.y || 0;
      cur = p;
    }
    return { x: ox, y: oy };
  }

  function getAbsoluteRect(cell) {
    const off = getAbsoluteOffset(cell);
    return {
      x: (cell.x || 0) + off.x,
      y: (cell.y || 0) + off.y,
      width: cell.width || 0,
      height: cell.height || 0
    };
  }

  function isDescendantOf(cell, ancestorIds) {
    let cur = cell;
    const seen = new Set();
    while (cur && cur.parent && cur.parent !== '0' && cur.parent !== '1' && !seen.has(cur.parent)) {
      if (ancestorIds.has(cur.parent)) return true;
      seen.add(cur.parent);
      cur = findCell(cur.parent);
    }
    return false;
  }

  function effectiveEdgeValue(edge) {
    if (edge.value && edge.value.trim()) return edge.value;
    const lblCell = state.cells.find((c) => c.kind === 'vertex' && c.parent === edge.id && isEdgeLabelVertex(c) && c.value);
    return lblCell ? lblCell.value : '';
  }

  // XML Import / Export
  async function decodeCompressedDiagramIfNeeded(text) {
    const trimmed = (text || '').trim();
    if (!trimmed || trimmed.startsWith('<')) return trimmed;
    if (typeof DecompressionStream === 'undefined') return trimmed;
    try {
      const bin = atob(trimmed);
      const bytes = new Uint8Array(bin.length);
      for (let i = 0; i < bin.length; i += 1) bytes[i] = bin.charCodeAt(i);
      const stream = new Blob([bytes]).stream().pipeThrough(new DecompressionStream('deflate-raw'));
      const rawText = await new Response(stream).text();
      return decodeURIComponent(rawText);
    } catch (_) {
      return trimmed;
    }
  }

  async function parseMxFileXML(xmlText) {
    const parser = new DOMParser();
    const doc = parser.parseFromString(xmlText, 'application/xml');
    const parseErr = doc.querySelector('parsererror');
    if (parseErr) {
      throw new Error(parseErr.textContent.trim().slice(0, 180) || 'Invalid XML');
    }

    let modelEl = doc.querySelector('mxGraphModel');
    if (!modelEl) {
      const diagramEl = doc.querySelector('diagram');
      if (diagramEl) {
        const inner = await decodeCompressedDiagramIfNeeded(diagramEl.textContent || '');
        if (inner.startsWith('<')) {
          const innerDoc = parser.parseFromString(inner, 'application/xml');
          modelEl = innerDoc.querySelector('mxGraphModel');
        }
      }
    }

    if (!modelEl) {
      if (doc.documentElement && doc.documentElement.tagName.toLowerCase() === 'mxfile') {
        return [];
      }
      throw new Error('Root element must contain <mxfile> or <mxGraphModel>.');
    }

    // Read grid / page preferences from mxGraphModel if present
    const gsAttr = parseFloat(modelEl.getAttribute('gridSize') || '');
    if (Number.isFinite(gsAttr) && gsAttr >= 5 && gsAttr <= 100) {
      state.gridSize = gsAttr;
      document.documentElement.style.setProperty('--wb-grid-size', `${gsAttr}px`);
    }
    const pwAttr = parseFloat(modelEl.getAttribute('pageWidth') || '');
    const phAttr = parseFloat(modelEl.getAttribute('pageHeight') || '');
    if (Number.isFinite(pwAttr) && pwAttr >= 200) state.pageWidth = pwAttr;
    if (Number.isFinite(phAttr) && phAttr >= 200) state.pageHeight = phAttr;

    const rootEl = modelEl.querySelector('root');
    if (!rootEl) return [];

    const cells = [];
    const cellNodes = Array.from(rootEl.children).filter((n) => n.tagName === 'mxCell' || n.tagName === 'object' || n.tagName === 'UserObject');
    let maxNum = 10;

    for (const rawNode of cellNodes) {
      const isWrapper = rawNode.tagName === 'object' || rawNode.tagName === 'UserObject';
      const node = isWrapper ? (rawNode.querySelector('mxCell') || rawNode) : rawNode;
      const id = (isWrapper ? rawNode.getAttribute('id') : null) || node.getAttribute('id') || makeCellId('cell');
      if (id === '0' || id === '1') continue;
      const numericMatch = id.match(/(\d+)$/);
      if (numericMatch) maxNum = Math.max(maxNum, parseInt(numericMatch[1], 10) + 1);

      const isEdge = node.getAttribute('edge') === '1';
      const isVertex = node.getAttribute('vertex') === '1' || !isEdge;
      const style = node.getAttribute('style') || '';
      const rawVal = (isWrapper ? rawNode.getAttribute('label') : null) || node.getAttribute('value') || '';
      const value = decodeLabel(rawVal);
      const parent = node.getAttribute('parent') || '1';
      const connectable = node.getAttribute('connectable') || null;
      const geom = node.querySelector('mxGeometry');

      if (isEdge) {
        const waypoints = [];
        let sourcePoint = null;
        let targetPoint = null;
        if (geom) {
          Array.from(geom.children).forEach((child) => {
            if (child.tagName === 'mxPoint') {
              const asAttr = child.getAttribute('as');
              const pt = { x: parseFloat(child.getAttribute('x') || '0'), y: parseFloat(child.getAttribute('y') || '0') };
              if (asAttr === 'sourcePoint') sourcePoint = pt;
              else if (asAttr === 'targetPoint') targetPoint = pt;
            } else if (child.tagName === 'Array' && child.getAttribute('as') === 'points') {
              Array.from(child.querySelectorAll('mxPoint')).forEach((wp) => {
                const wx = parseFloat(wp.getAttribute('x') || '0');
                const wy = parseFloat(wp.getAttribute('y') || '0');
                if (Number.isFinite(wx) && Number.isFinite(wy)) {
                  waypoints.push({ x: wx, y: wy });
                }
              });
            }
          });
        }
        cells.push({
          id,
          kind: 'edge',
          parent,
          value,
          style: style || 'edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=#475569;strokeWidth=1.5;endArrow=classic;',
          source: node.getAttribute('source') || null,
          target: node.getAttribute('target') || null,
          sourcePoint: sourcePoint || { x: 100, y: 100 },
          targetPoint: targetPoint || { x: 240, y: 100 },
          waypoints
        });
      } else if (isVertex) {
        const x = geom ? parseFloat(geom.getAttribute('x') || '0') : 100;
        const y = geom ? parseFloat(geom.getAttribute('y') || '0') : 100;
        const width = geom ? parseFloat(geom.getAttribute('width') || '120') : 120;
        const height = geom ? parseFloat(geom.getAttribute('height') || '60') : 60;
        cells.push({
          id,
          kind: 'vertex',
          parent,
          connectable,
          value,
          style: style || 'rounded=1;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#475569;strokeWidth=1.5;',
          x: Number.isFinite(x) ? x : 0,
          y: Number.isFinite(y) ? y : 0,
          width: Math.max(16, Number.isFinite(width) ? width : 120),
          height: Math.max(14, Number.isFinite(height) ? height : 60)
        });
      }
    }

    state.nextId = Math.max(state.nextId, maxNum);
    return cells;
  }

  function serializeMxFileXML() {
    const lines = [
      '<mxfile host="Topograph" version="2.0">',
      '  <diagram id="page-1" name="Page-1">',
      `    <mxGraphModel dx="1200" dy="800" grid="${state.gridEnabled ? 1 : 0}" gridSize="${Math.round(state.gridSize)}" guides="${state.guidesEnabled ? 1 : 0}" tooltips="1" connect="1" arrows="1" fold="1" page="${state.pageView ? 1 : 0}" pageScale="1" pageWidth="${Math.round(state.pageWidth)}" pageHeight="${Math.round(state.pageHeight)}">`,
      '      <root>',
      '        <mxCell id="0" />',
      '        <mxCell id="1" parent="0" />'
    ];

    for (const c of state.cells) {
      const styleAttr = escapeXml(c.style || '');
      const valAttr = escapeXml(c.value || '');
      const parentAttr = escapeXml(c.parent || '1');
      if (c.kind === 'vertex') {
        const connAttr = c.connectable === '0' ? ' connectable="0"' : '';
        lines.push(`        <mxCell id="${escapeXml(c.id)}" value="${valAttr}" style="${styleAttr}" vertex="1"${connAttr} parent="${parentAttr}">`);
        lines.push(`          <mxGeometry x="${Math.round(c.x)}" y="${Math.round(c.y)}" width="${Math.round(c.width)}" height="${Math.round(c.height)}" as="geometry" />`);
        lines.push('        </mxCell>');
      } else {
        const srcAttr = c.source ? ` source="${escapeXml(c.source)}"` : '';
        const tgtAttr = c.target ? ` target="${escapeXml(c.target)}"` : '';
        lines.push(`        <mxCell id="${escapeXml(c.id)}" value="${valAttr}" style="${styleAttr}" edge="1" parent="${parentAttr}"${srcAttr}${tgtAttr}>`);
        lines.push('          <mxGeometry relative="1" as="geometry">');
        if (!c.source && c.sourcePoint) {
          lines.push(`            <mxPoint x="${Math.round(c.sourcePoint.x)}" y="${Math.round(c.sourcePoint.y)}" as="sourcePoint" />`);
        }
        if (!c.target && c.targetPoint) {
          lines.push(`            <mxPoint x="${Math.round(c.targetPoint.x)}" y="${Math.round(c.targetPoint.y)}" as="targetPoint" />`);
        }
        if (c.waypoints && c.waypoints.length > 0) {
          lines.push('            <Array as="points">');
          c.waypoints.forEach((wp) => {
            lines.push(`              <mxPoint x="${Math.round(wp.x)}" y="${Math.round(wp.y)}" />`);
          });
          lines.push('            </Array>');
        }
        lines.push('          </mxGeometry>');
        lines.push('        </mxCell>');
      }
    }

    lines.push('      </root>');
    lines.push('    </mxGraphModel>');
    lines.push('  </diagram>');
    lines.push('</mxfile>');
    return lines.join('\n') + '\n';
  }

  function scheduleEmitXML() {
    if (state.suppressEmit) return;
    if (state.emitTimer) clearTimeout(state.emitTimer);
    state.emitTimer = setTimeout(() => {
      state.emitTimer = null;
      const xml = serializeMxFileXML();
      const bbox = computeContentBounds();
      postMessage('whiteboardXMLChanged', {
        xml,
        width: Math.round(bbox.width),
        height: Math.round(bbox.height),
        elementCount: visibleContentCount()
      });
    }, 150);
  }

  function visibleContentCount() {
    return state.cells.filter((c) => !isEdgeLabelVertex(c)).length;
  }

  // Geometry & Edge Routing
  function vertexCenterAbs(v) {
    const r = getAbsoluteRect(v);
    return { x: r.x + r.width / 2, y: r.y + r.height / 2 };
  }

  function anchorOnVertex(v, otherPt, relX, relY) {
    const r = getAbsoluteRect(v);
    if (Number.isFinite(relX) && Number.isFinite(relY)) {
      const px = r.x + r.width * relX;
      const py = r.y + r.height * relY;
      let side = 'e';
      if (relX <= 0.05) side = 'w';
      else if (relX >= 0.95) side = 'e';
      else if (relY <= 0.05) side = 'n';
      else if (relY >= 0.95) side = 's';
      return { x: px, y: py, side };
    }
    const cx = r.x + r.width / 2;
    const cy = r.y + r.height / 2;
    const dx = otherPt.x - cx;
    const dy = otherPt.y - cy;
    if (Math.abs(dx) < 0.001 && Math.abs(dy) < 0.001) return { x: r.x + r.width, y: cy, side: 'e' };
    if (Math.abs(dx) * r.height > Math.abs(dy) * r.width) {
      return dx >= 0 ? { x: r.x + r.width, y: cy, side: 'e' } : { x: r.x, y: cy, side: 'w' };
    }
    return dy >= 0 ? { x: cx, y: r.y + r.height, side: 's' } : { x: cx, y: r.y, side: 'n' };
  }

  function edgeEndpoints(edge) {
    const st = parseStyle(edge.style);
    const parentOff = getAbsoluteOffset(edge);
    const srcCell = edge.source ? findCell(edge.source) : null;
    const tgtCell = edge.target ? findCell(edge.target) : null;
    const firstWp = edge.waypoints && edge.waypoints.length > 0
      ? { x: edge.waypoints[0].x + parentOff.x, y: edge.waypoints[0].y + parentOff.y }
      : null;
    const lastWp = edge.waypoints && edge.waypoints.length > 0
      ? { x: edge.waypoints[edge.waypoints.length - 1].x + parentOff.x, y: edge.waypoints[edge.waypoints.length - 1].y + parentOff.y }
      : null;

    const rawSrcPt = edge.sourcePoint ? { x: edge.sourcePoint.x + parentOff.x, y: edge.sourcePoint.y + parentOff.y } : { x: 100, y: 100 };
    const rawTgtPt = edge.targetPoint ? { x: edge.targetPoint.x + parentOff.x, y: edge.targetPoint.y + parentOff.y } : { x: 240, y: 100 };

    const approxSrc = srcCell ? vertexCenterAbs(srcCell) : rawSrcPt;
    const approxTgt = tgtCell ? vertexCenterAbs(tgtCell) : rawTgtPt;

    const exitX = st.exitX !== undefined ? parseFloat(st.exitX) : NaN;
    const exitY = st.exitY !== undefined ? parseFloat(st.exitY) : NaN;
    const entryX = st.entryX !== undefined ? parseFloat(st.entryX) : NaN;
    const entryY = st.entryY !== undefined ? parseFloat(st.entryY) : NaN;

    const p1 = srcCell ? anchorOnVertex(srcCell, firstWp || approxTgt, exitX, exitY) : { ...rawSrcPt, side: 'e' };
    const p2 = tgtCell ? anchorOnVertex(tgtCell, lastWp || approxSrc, entryX, entryY) : { ...rawTgtPt, side: 'w' };
    return { p1, p2, parentOff };
  }

  function roundedOrthogonalPath(pts, radius) {
    if (pts.length < 2) return '';
    if (pts.length === 2 || radius <= 0) {
      return pts.map((pt, idx) => `${idx === 0 ? 'M' : 'L'} ${pt.x} ${pt.y}`).join(' ');
    }
    const segs = [`M ${pts[0].x} ${pts[0].y}`];
    for (let i = 1; i < pts.length - 1; i += 1) {
      const a = pts[i - 1];
      const b = pts[i];
      const c = pts[i + 1];
      const d1 = Math.hypot(b.x - a.x, b.y - a.y);
      const d2 = Math.hypot(c.x - b.x, c.y - b.y);
      const r = Math.min(radius, d1 / 2, d2 / 2);
      if (r < 1) {
        segs.push(`L ${b.x} ${b.y}`);
        continue;
      }
      const pBefore = {
        x: b.x - ((b.x - a.x) / d1) * r,
        y: b.y - ((b.y - a.y) / d1) * r
      };
      const pAfter = {
        x: b.x + ((c.x - b.x) / d2) * r,
        y: b.y + ((c.y - b.y) / d2) * r
      };
      segs.push(`L ${pBefore.x} ${pBefore.y}`);
      segs.push(`Q ${b.x} ${b.y} ${pAfter.x} ${pAfter.y}`);
    }
    const last = pts[pts.length - 1];
    segs.push(`L ${last.x} ${last.y}`);
    return segs.join(' ');
  }

  function polylineMidpoint(pts) {
    let total = 0;
    const lengths = [];
    for (let i = 1; i < pts.length; i += 1) {
      const len = Math.hypot(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y);
      lengths.push(len);
      total += len;
    }
    if (total < 0.001) return { x: pts[0].x, y: pts[0].y };
    let target = total / 2;
    for (let i = 0; i < lengths.length; i += 1) {
      if (target <= lengths[i] || i === lengths.length - 1) {
        const t = lengths[i] > 0 ? target / lengths[i] : 0;
        return {
          x: pts[i].x + (pts[i + 1].x - pts[i].x) * t,
          y: pts[i].y + (pts[i + 1].y - pts[i].y) * t
        };
      }
      target -= lengths[i];
    }
    return { x: pts[0].x, y: pts[0].y };
  }

  function simplifyOrthogonalPoints(pts) {
    if (!pts || pts.length <= 2) return pts || [];
    const deduped = [pts[0]];
    for (let i = 1; i < pts.length; i += 1) {
      const prev = deduped[deduped.length - 1];
      if (Math.hypot(pts[i].x - prev.x, pts[i].y - prev.y) > 0.8) {
        deduped.push({ x: pts[i].x, y: pts[i].y });
      }
    }
    if (deduped.length <= 2) return deduped;
    const out = [deduped[0]];
    for (let i = 1; i < deduped.length - 1; i += 1) {
      const a = out[out.length - 1];
      const b = deduped[i];
      const c = deduped[i + 1];
      const sameX = Math.abs(a.x - b.x) < 0.8 && Math.abs(b.x - c.x) < 0.8;
      const sameY = Math.abs(a.y - b.y) < 0.8 && Math.abs(b.y - c.y) < 0.8;
      if (!sameX && !sameY) {
        out.push(b);
      }
    }
    out.push(deduped[deduped.length - 1]);
    return out;
  }

  function stubPointFromSide(pt, dist) {
    switch (pt.side) {
      case 'w': return { x: pt.x - dist, y: pt.y };
      case 'n': return { x: pt.x, y: pt.y - dist };
      case 's': return { x: pt.x, y: pt.y + dist };
      default: return { x: pt.x + dist, y: pt.y };
    }
  }

  function computeOrthogonalAutoPoints(edge, p1, p2) {
    const STUB = 24;
    const p1H = (p1.side === 'e' || p1.side === 'w');
    const p2H = (p2.side === 'e' || p2.side === 'w');
    const srcCell = edge.source ? findCell(edge.source) : null;
    const tgtCell = edge.target ? findCell(edge.target) : null;
    const rSrc = srcCell ? getAbsoluteRect(srcCell) : null;
    const rTgt = tgtCell ? getAbsoluteRect(tgtCell) : null;

    if (p1H && p2H) {
      if (p1.side !== p2.side) {
        const forward = p1.side === 'e' ? (p2.x >= p1.x + 4) : (p2.x <= p1.x - 4);
        if (forward) {
          const mx = (p1.x + p2.x) / 2;
          return simplifyOrthogonalPoints([p1, { x: mx, y: p1.y }, { x: mx, y: p2.y }, p2]);
        }
        const s1 = stubPointFromSide(p1, STUB);
        const e1 = stubPointFromSide(p2, STUB);
        let midY = (p1.y + p2.y) / 2;
        if (rSrc && rTgt) {
          const overlapTop = Math.max(rSrc.y, rTgt.y);
          const overlapBot = Math.min(rSrc.y + rSrc.height, rTgt.y + rTgt.height);
          if (overlapBot > overlapTop - 24) {
            const topY = Math.min(rSrc.y, rTgt.y) - STUB;
            const botY = Math.max(rSrc.y + rSrc.height, rTgt.y + rTgt.height) + STUB;
            midY = Math.abs(midY - topY) <= Math.abs(midY - botY) ? topY : botY;
          }
        }
        return simplifyOrthogonalPoints([p1, s1, { x: s1.x, y: midY }, { x: e1.x, y: midY }, e1, p2]);
      }
      const corridorX = p1.side === 'e'
        ? Math.max(p1.x, p2.x) + STUB
        : Math.min(p1.x, p2.x) - STUB;
      return simplifyOrthogonalPoints([p1, { x: corridorX, y: p1.y }, { x: corridorX, y: p2.y }, p2]);
    }

    if (!p1H && !p2H) {
      if (p1.side !== p2.side) {
        const forward = p1.side === 's' ? (p2.y >= p1.y + 4) : (p2.y <= p1.y - 4);
        if (forward) {
          const my = (p1.y + p2.y) / 2;
          return simplifyOrthogonalPoints([p1, { x: p1.x, y: my }, { x: p2.x, y: my }, p2]);
        }
        const s1 = stubPointFromSide(p1, STUB);
        const e1 = stubPointFromSide(p2, STUB);
        let midX = (p1.x + p2.x) / 2;
        if (rSrc && rTgt) {
          const overlapL = Math.max(rSrc.x, rTgt.x);
          const overlapR = Math.min(rSrc.x + rSrc.width, rTgt.x + rTgt.width);
          if (overlapR > overlapL - 24) {
            const leftX = Math.min(rSrc.x, rTgt.x) - STUB;
            const rightX = Math.max(rSrc.x + rSrc.width, rTgt.x + rTgt.width) + STUB;
            midX = Math.abs(midX - leftX) <= Math.abs(midX - rightX) ? leftX : rightX;
          }
        }
        return simplifyOrthogonalPoints([p1, s1, { x: midX, y: s1.y }, { x: midX, y: e1.y }, e1, p2]);
      }
      const corridorY = p1.side === 's'
        ? Math.max(p1.y, p2.y) + STUB
        : Math.min(p1.y, p2.y) - STUB;
      return simplifyOrthogonalPoints([p1, { x: p1.x, y: corridorY }, { x: p2.x, y: corridorY }, p2]);
    }

    // Perpendicular ports (one horizontal, one vertical)
    if (p1H && !p2H) {
      const p1Forward = p1.side === 'e' ? (p2.x >= p1.x + 8) : (p2.x <= p1.x - 8);
      const p2Forward = p2.side === 'n' ? (p1.y <= p2.y - 8) : (p1.y >= p2.y + 8);
      if (p1Forward && p2Forward) {
        return simplifyOrthogonalPoints([p1, { x: p2.x, y: p1.y }, p2]);
      }
      const s1 = stubPointFromSide(p1, STUB);
      const e1 = stubPointFromSide(p2, STUB);
      return simplifyOrthogonalPoints([p1, s1, { x: s1.x, y: e1.y }, e1, p2]);
    }

    const p1Forward = p1.side === 's' ? (p2.y >= p1.y + 8) : (p2.y <= p1.y - 8);
    const p2Forward = p2.side === 'w' ? (p1.x <= p2.x - 8) : (p1.x >= p2.x + 8);
    if (p1Forward && p2Forward) {
      return simplifyOrthogonalPoints([p1, { x: p1.x, y: p2.y }, p2]);
    }
    const s1 = stubPointFromSide(p1, STUB);
    const e1 = stubPointFromSide(p2, STUB);
    return simplifyOrthogonalPoints([p1, s1, { x: e1.x, y: s1.y }, e1, p2]);
  }

  function buildManualOrthogonalPoints(p1, absWps, p2) {
    const pts = [p1];
    const firstWp = absWps[0];
    const p1H = (p1.side === 'e' || p1.side === 'w');
    if (Math.abs(p1.x - firstWp.x) > 1 && Math.abs(p1.y - firstWp.y) > 1) {
      pts.push(p1H ? { x: firstWp.x, y: p1.y } : { x: p1.x, y: firstWp.y });
    }
    for (const wp of absWps) {
      const prev = pts[pts.length - 1];
      if (Math.abs(prev.x - wp.x) > 1 && Math.abs(prev.y - wp.y) > 1) {
        pts.push({ x: wp.x, y: prev.y });
      }
      pts.push(wp);
    }
    const last = pts[pts.length - 1];
    const p2H = (p2.side === 'e' || p2.side === 'w');
    if (Math.abs(last.x - p2.x) > 1 && Math.abs(last.y - p2.y) > 1) {
      pts.push(p2H ? { x: last.x, y: p2.y } : { x: p2.x, y: last.y });
    }
    pts.push(p2);
    return simplifyOrthogonalPoints(pts);
  }

  function nearestPortOnVertex(v, pt) {
    const r = getAbsoluteRect(v);
    const candidates = [
      { x: r.x + r.width / 2, y: r.y, relX: 0.5, relY: 0, side: 'n' },
      { x: r.x + r.width, y: r.y + r.height / 2, relX: 1, relY: 0.5, side: 'e' },
      { x: r.x + r.width / 2, y: r.y + r.height, relX: 0.5, relY: 1, side: 's' },
      { x: r.x, y: r.y + r.height / 2, relX: 0, relY: 0.5, side: 'w' }
    ];
    let best = candidates[0];
    let bestDist = Infinity;
    for (const c of candidates) {
      const d = Math.hypot(pt.x - c.x, pt.y - c.y);
      if (d < bestDist) {
        bestDist = d;
        best = c;
      }
    }
    return best;
  }

  function computeEdgePath(edge) {
    const style = parseStyle(edge.style);
    const { p1, p2, parentOff } = edgeEndpoints(edge);
    const mid = { x: (p1.x + p2.x) / 2, y: (p1.y + p2.y) / 2 };
    const absWps = (edge.waypoints || []).map((wp) => ({
      x: wp.x + parentOff.x,
      y: wp.y + parentOff.y
    }));

    if (style.curved === '1') {
      if (absWps.length > 0) {
        const pts = [p1, ...absWps, p2];
        let d = `M ${pts[0].x} ${pts[0].y}`;
        for (let i = 1; i < pts.length - 1; i += 1) {
          const xc = (pts[i].x + pts[i + 1].x) / 2;
          const yc = (pts[i].y + pts[i + 1].y) / 2;
          d += ` Q ${pts[i].x} ${pts[i].y} ${xc} ${yc}`;
        }
        const last = pts[pts.length - 1];
        const prev = pts[pts.length - 2];
        d += ` Q ${prev.x} ${prev.y} ${last.x} ${last.y}`;
        return { d, p1, p2, pts, labelPos: polylineMidpoint(pts) };
      }
      const dx = p2.x - p1.x;
      const dy = p2.y - p1.y;
      let c1x = p1.x + dx * 0.45;
      let c1y = p1.y;
      let c2x = p2.x - dx * 0.45;
      let c2y = p2.y;
      if (Math.abs(dy) > Math.abs(dx)) {
        c1x = p1.x;
        c1y = p1.y + dy * 0.45;
        c2x = p2.x;
        c2y = p2.y - dy * 0.45;
      }
      const labelPos = {
        x: 0.125 * p1.x + 0.375 * c1x + 0.375 * c2x + 0.125 * p2.x,
        y: 0.125 * p1.y + 0.375 * c1y + 0.375 * c2y + 0.125 * p2.y
      };
      return {
        d: `M ${p1.x} ${p1.y} C ${c1x} ${c1y}, ${c2x} ${c2y}, ${p2.x} ${p2.y}`,
        p1,
        p2,
        pts: [p1, p2],
        labelPos
      };
    }

    if (style.edgeStyle === 'orthogonalEdgeStyle') {
      const pts = absWps.length > 0
        ? buildManualOrthogonalPoints(p1, absWps, p2)
        : computeOrthogonalAutoPoints(edge, p1, p2);
      const cornerRadius = style.rounded === '0' ? 0 : 8;
      return {
        d: roundedOrthogonalPath(pts, cornerRadius),
        p1,
        p2,
        pts,
        labelPos: polylineMidpoint(pts)
      };
    }

    const pts = [p1, ...absWps, p2];
    const d = pts.map((pt, idx) => `${idx === 0 ? 'M' : 'L'} ${pt.x} ${pt.y}`).join(' ');
    return { d, p1, p2, pts, labelPos: absWps.length > 0 ? polylineMidpoint(pts) : mid };
  }

  function computeContentBounds() {
    let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
    for (const c of state.cells) {
      if (isEdgeLabelVertex(c)) continue;
      if (c.kind === 'vertex') {
        const r = getAbsoluteRect(c);
        minX = Math.min(minX, r.x);
        minY = Math.min(minY, r.y);
        maxX = Math.max(maxX, r.x + r.width);
        maxY = Math.max(maxY, r.y + r.height);
      } else {
        const { pts } = computeEdgePath(c);
        for (const p of pts) {
          minX = Math.min(minX, p.x);
          minY = Math.min(minY, p.y);
          maxX = Math.max(maxX, p.x);
          maxY = Math.max(maxY, p.y);
        }
      }
    }
    if (!Number.isFinite(minX)) {
      return { minX: 0, minY: 0, width: 800, height: 500 };
    }
    return {
      minX,
      minY,
      width: Math.max(80, maxX - minX),
      height: Math.max(60, maxY - minY)
    };
  }

  // SVG Rendering Helpers
  function el(tag, attrs, textContent) {
    const node = document.createElementNS(SVG_NS, tag);
    if (attrs) {
      Object.entries(attrs).forEach(([k, v]) => {
        if (v !== undefined && v !== null) node.setAttribute(k, String(v));
      });
    }
    if (textContent !== undefined && textContent !== null) {
      node.textContent = textContent;
    }
    return node;
  }

  function resolveFontFamily(raw) {
    if (!raw) return '-apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif';
    const lowered = raw.toLowerCase();
    if (lowered.includes('mono') || lowered.includes('courier') || lowered.includes('menlo') || lowered.includes('consolas')) {
      return 'ui-monospace, SFMono-Regular, Menlo, Consolas, monospace';
    }
    if (lowered.includes('georgia') || lowered.includes('times') || lowered.includes('serif')) {
      return 'Georgia, "Times New Roman", serif';
    }
    if (lowered.includes('helvetica') || lowered.includes('arial')) {
      return '"Helvetica Neue", Helvetica, Arial, sans-serif';
    }
    return raw;
  }

  function wrapLines(text, maxWidth, fontSize, fontFamily, fontWeight, fontStyleCss, shouldWrap) {
    const paragraphs = String(text).split('\n');
    if (!shouldWrap || !maxWidth || maxWidth < 24 || !measureCtx) {
      return paragraphs;
    }
    measureCtx.font = `${fontStyleCss} ${fontWeight} ${fontSize}px ${fontFamily}`;
    const out = [];
    for (const para of paragraphs) {
      if (!para) {
        out.push('');
        continue;
      }
      const words = para.split(/(\s+)/);
      let current = '';
      for (const part of words) {
        const candidate = current + part;
        if (current.trim().length > 0 && measureCtx.measureText(candidate.trimEnd()).width > maxWidth) {
          out.push(current.trimEnd());
          current = part.trimStart();
        } else {
          current = candidate;
        }
      }
      if (current.length > 0 || out.length === 0) {
        out.push(current.trimEnd());
      }
    }
    return out;
  }

  function createRichLabelElement(text, box, style, options = {}) {
    if (!text) return null;
    const isDarkBackdrop = state.backdrop === 'dark';
    const fontSize = parseFloat(style.fontSize || (options.isEdge ? '11' : '13')) || 13;
    const fontFamily = resolveFontFamily(style.fontFamily);
    const fontStyleBits = parseInt(style.fontStyle || '0', 10) || 0;
    const isBold = (fontStyleBits & 1) !== 0;
    const isItalic = (fontStyleBits & 2) !== 0;
    const isUnderline = (fontStyleBits & 4) !== 0;
    const fontWeight = isBold ? '700' : '400';
    const fontStyleCss = isItalic ? 'italic' : 'normal';

    let fontColor = style.fontColor && style.fontColor !== 'default'
      ? style.fontColor
      : (isDarkBackdrop && (options.fill === 'none' || style.text === '1' || options.isEdge || options.isExternalLabel) ? '#f1f5f9' : '#0f172a');
    if (isDarkBackdrop && (style.text === '1' || options.isExternalLabel) && (!style.fontColor || style.fontColor === '#0f172a' || style.fontColor === '#000000')) {
      fontColor = '#f1f5f9';
    }

    const align = options.align || style.align || 'center';
    const vAlign = options.verticalAlign || style.verticalAlign || 'middle';
    const shouldWrap = style.whiteSpace === 'wrap' || style.whiteSpace === '1' || options.forceWrap;
    const padX = options.padX !== undefined ? options.padX : 8;
    const padY = options.padY !== undefined ? options.padY : 6;
    const wrapMaxWidth = Math.max(24, box.width - padX * 2);

    const lines = wrapLines(text, wrapMaxWidth, fontSize, fontFamily, fontWeight, fontStyleCss, shouldWrap);
    const lineHeight = fontSize * 1.28;
    const totalHeight = lines.length * lineHeight;

    let anchor = 'middle';
    let tx = box.x + box.width / 2;
    if (align === 'left') {
      anchor = 'start';
      tx = box.x + padX;
    } else if (align === 'right') {
      anchor = 'end';
      tx = box.x + box.width - padX;
    }

    let startY;
    if (vAlign === 'top') {
      startY = box.y + padY + lineHeight * 0.5;
    } else if (vAlign === 'bottom') {
      startY = box.y + box.height - padY - totalHeight + lineHeight * 0.5;
    } else {
      startY = box.y + (box.height - totalHeight) / 2 + lineHeight * 0.5;
    }

    const attrs = {
      x: tx,
      y: startY,
      'text-anchor': anchor,
      'dominant-baseline': 'central',
      'font-family': fontFamily,
      'font-size': fontSize,
      'font-weight': fontWeight,
      'font-style': fontStyleCss,
      fill: fontColor,
      'pointer-events': 'none'
    };
    if (isUnderline) {
      attrs['text-decoration'] = 'underline';
    }

    const textEl = el('text', attrs);
    lines.forEach((line, i) => {
      const tspan = el('tspan', {
        x: tx,
        dy: i === 0 ? 0 : lineHeight
      }, line || ' ');
      textEl.appendChild(tspan);
    });
    return textEl;
  }

  function strokeDashArrayForStyle(style) {
    if (style.dashed !== '1') return null;
    if (style.dashPattern === '1 2' || style.dashPattern === '1 3' || style.dashPattern === 'dotted') {
      return '2 3';
    }
    if (style.dashPattern) return style.dashPattern;
    return '6 4';
  }

  function buildGradientFill(cellId, fill, style) {
    if (!style.gradientColor || style.gradientColor === 'none' || fill === 'none') {
      return fill;
    }
    const gradId = `wb-grad-${cellId.replace(/[^a-zA-Z0-9_-]/g, '_')}`;
    const dir = (style.gradientDirection || 'south').toLowerCase();
    let x1 = '0%', y1 = '0%', x2 = '0%', y2 = '100%';
    if (dir === 'east') { x2 = '100%'; y2 = '0%'; }
    else if (dir === 'west') { x1 = '100%'; x2 = '0%'; y2 = '0%'; }
    else if (dir === 'north') { y1 = '100%'; y2 = '0%'; }
    const grad = el('linearGradient', { id: gradId, x1, y1, x2, y2, 'data-dynamic-def': '1' });
    grad.appendChild(el('stop', { offset: '0%', 'stop-color': fill }));
    grad.appendChild(el('stop', { offset: '100%', 'stop-color': style.gradientColor }));
    defsEl.appendChild(grad);
    return `url(#${gradId})`;
  }

  function renderVertexShape(cell, style) {
    const abs = getAbsoluteRect(cell);
    const x = abs.x;
    const y = abs.y;
    const w = abs.width;
    const h = abs.height;

    const gAttrs = { 'data-cell-id': cell.id, style: 'cursor: move;' };
    const rotation = parseFloat(style.rotation || '0');
    if (Number.isFinite(rotation) && Math.abs(rotation) > 0.01) {
      gAttrs.transform = `rotate(${rotation} ${x + w / 2} ${y + h / 2})`;
    }
    const opacity = parseFloat(style.opacity || '100');
    if (Number.isFinite(opacity) && opacity < 100) {
      gAttrs.opacity = Math.max(0.05, Math.min(1, opacity / 100));
    }
    if (style.shadow === '1' && style.text !== '1' && style.group !== '1') {
      gAttrs.filter = 'url(#wb-shadow)';
    }

    const g = el('g', gAttrs);
    let rawFill = style.fillColor && style.fillColor !== 'default' ? style.fillColor : (style.text === '1' || style.group === '1' ? 'none' : '#ffffff');
    const stroke = style.strokeColor && style.strokeColor !== 'default'
      ? style.strokeColor
      : (style.text === '1' || style.group === '1' ? 'none' : '#475569');
    const strokeWidth = parseFloat(style.strokeWidth || (style.group === '1' ? '0' : '1.5')) || 1.5;
    const dashed = strokeDashArrayForStyle(style);
    const shape = style.shape || '';
    const fill = buildGradientFill(cell.id, rawFill, style);
    const strokeAttr = stroke === 'none' ? 'none' : stroke;

    const commonShapeAttrs = {
      fill: fill === 'none' ? 'transparent' : fill,
      stroke: strokeAttr,
      'stroke-width': strokeAttr === 'none' ? 0 : strokeWidth,
      'stroke-dasharray': dashed,
      'stroke-linejoin': 'round',
      'stroke-linecap': 'round'
    };

    if (shape === 'topographFreehand' && style.topographPoints) {
      const pts = style.topographPoints.split('|').map((pair) => {
        const [px, py] = pair.split(',').map(Number);
        return { x: x + (px || 0) * w, y: y + (py || 0) * h };
      });
      if (pts.length > 1) {
        const d = pts.map((p, idx) => `${idx === 0 ? 'M' : 'L'} ${p.x.toFixed(1)} ${p.y.toFixed(1)}`).join(' ');
        g.appendChild(el('path', {
          d,
          fill: 'none',
          stroke: stroke === 'none' ? '#0284c7' : stroke,
          'stroke-width': Math.max(2, strokeWidth),
          'stroke-linecap': 'round',
          'stroke-linejoin': 'round'
        }));
      }
      g.appendChild(el('rect', { x, y, width: w, height: h, fill: 'transparent', stroke: 'none' }));
      return g;
    }

    if (style.group === '1') {
      g.appendChild(el('rect', { x, y, width: w, height: h, fill: 'transparent', stroke: 'none' }));
      if (cell.value) {
        const lbl = createRichLabelElement(cell.value, { x, y, width: w, height: h }, style, { fill: 'none' });
        if (lbl) g.appendChild(lbl);
      }
      return g;
    }

    if (style.text === '1') {
      g.appendChild(el('rect', {
        x, y, width: w, height: h,
        fill: rawFill === 'none' ? 'transparent' : fill,
        stroke: strokeAttr,
        'stroke-width': strokeAttr === 'none' ? 0 : strokeWidth,
        'stroke-dasharray': dashed
      }));
      const lbl = createRichLabelElement(cell.value, { x, y, width: w, height: h }, style, {
        fill: rawFill,
        padX: 4,
        padY: 3,
        forceWrap: true
      });
      if (lbl) g.appendChild(lbl);
      return g;
    }

    if (shape === 'umlActor') {
      // Crisp UML stick actor inside cell box
      const cx = x + w / 2;
      const headR = Math.min(12, Math.min(w, h) * 0.16);
      const headY = y + headR + 3;
      const neckY = headY + headR;
      const hipY = y + h * 0.64;
      const footY = y + h - 3;
      const armY = neckY + (hipY - neckY) * 0.32;
      const span = Math.min(w * 0.42, 22);
      const sCol = stroke === 'none' ? '#334155' : stroke;

      g.appendChild(el('rect', { x, y, width: w, height: h, fill: 'transparent', stroke: 'none' }));
      g.appendChild(el('circle', { cx, cy: headY, r: headR, fill: rawFill === 'none' ? '#ffffff' : fill, stroke: sCol, 'stroke-width': strokeWidth }));
      g.appendChild(el('line', { x1: cx, y1: neckY, x2: cx, y2: hipY, stroke: sCol, 'stroke-width': strokeWidth, 'stroke-linecap': 'round' }));
      g.appendChild(el('line', { x1: cx - span, y1: armY, x2: cx + span, y2: armY, stroke: sCol, 'stroke-width': strokeWidth, 'stroke-linecap': 'round' }));
      g.appendChild(el('line', { x1: cx, y1: hipY, x2: cx - span * 0.85, y2: footY, stroke: sCol, 'stroke-width': strokeWidth, 'stroke-linecap': 'round' }));
      g.appendChild(el('line', { x1: cx, y1: hipY, x2: cx + span * 0.85, y2: footY, stroke: sCol, 'stroke-width': strokeWidth, 'stroke-linecap': 'round' }));

      const vPos = style.verticalLabelPosition || 'bottom';
      const labelBox = vPos === 'top'
        ? { x: x - 24, y: y - 24, width: w + 48, height: 22 }
        : (vPos === 'middle'
          ? { x, y, width: w, height: h }
          : { x: x - 28, y: y + h + 2, width: w + 56, height: 26 });
      const lbl = createRichLabelElement(cell.value, labelBox, style, {
        isExternalLabel: vPos !== 'middle',
        verticalAlign: vPos === 'bottom' ? 'top' : (vPos === 'top' ? 'bottom' : 'middle'),
        padX: 2,
        padY: 1
      });
      if (lbl) g.appendChild(lbl);
      return g;
    }

    if (style.swimlane === '1') {
      const startSize = Math.max(22, Math.min(h * 0.45, parseFloat(style.startSize || '28') || 28));
      const arcPct = parseFloat(style.arcSize || '8') || 8;
      const rx = style.rounded === '0' ? 2 : Math.min(12, Math.min(w, h) * (arcPct / 100));
      g.appendChild(el('rect', {
        ...commonShapeAttrs,
        x, y, width: w, height: h, rx, ry: rx,
        'fill-opacity': rawFill === 'none' ? 0 : 0.65
      }));
      if (strokeAttr !== 'none') {
        g.appendChild(el('line', {
          x1: x, y1: y + startSize, x2: x + w, y2: y + startSize,
          stroke: strokeAttr,
          'stroke-width': Math.max(1, strokeWidth * 0.85)
        }));
      }
      const hdrLbl = createRichLabelElement(cell.value, { x, y, width: w, height: startSize }, style, {
        fill: rawFill,
        padX: 10,
        padY: 3
      });
      if (hdrLbl) g.appendChild(hdrLbl);
      return g;
    }

    let labelBox = { x, y, width: w, height: h };

    if (shape === 'cylinder3' || shape === 'cylinder' || shape === 'datastore') {
      const ry = Math.min(13, h * 0.17);
      const bodyD = `M ${x} ${y + ry} L ${x} ${y + h - ry} A ${w / 2} ${ry} 0 0 0 ${x + w} ${y + h - ry} L ${x + w} ${y + ry} Z`;
      g.appendChild(el('path', { ...commonShapeAttrs, d: bodyD }));
      g.appendChild(el('ellipse', {
        cx: x + w / 2, cy: y + ry, rx: w / 2, ry,
        fill: rawFill === 'none' ? 'transparent' : fill,
        stroke: strokeAttr,
        'stroke-width': strokeAttr === 'none' ? 0 : strokeWidth
      }));
      labelBox = { x, y: y + ry * 1.4, width: w, height: Math.max(20, h - ry * 1.6) };
    } else if (style.rhombus === '1' || shape === 'rhombus') {
      const pts = `${x + w / 2},${y} ${x + w},${y + h / 2} ${x + w / 2},${y + h} ${x},${y + h / 2}`;
      g.appendChild(el('polygon', { ...commonShapeAttrs, points: pts }));
      labelBox = { x: x + w * 0.16, y: y + h * 0.16, width: w * 0.68, height: h * 0.68 };
    } else if (shape === 'cloud') {
      const d = `M ${x + w * 0.25} ${y + h * 0.78} ` +
        `C ${x + w * 0.05} ${y + h * 0.78}, ${x + w * 0.02} ${y + h * 0.45}, ${x + w * 0.2} ${y + h * 0.38} ` +
        `C ${x + w * 0.22} ${y + h * 0.12}, ${x + w * 0.52} ${y + h * 0.06}, ${x + w * 0.64} ${y + h * 0.24} ` +
        `C ${x + w * 0.85} ${y + h * 0.18}, ${x + w * 0.98} ${y + h * 0.45}, ${x + w * 0.86} ${y + h * 0.65} ` +
        `C ${x + w * 0.94} ${y + h * 0.78}, ${x + w * 0.8} ${y + h * 0.85}, ${x + w * 0.68} ${y + h * 0.8} ` +
        `C ${x + w * 0.56} ${y + h * 0.92}, ${x + w * 0.36} ${y + h * 0.88}, ${x + w * 0.25} ${y + h * 0.78} Z`;
      g.appendChild(el('path', { ...commonShapeAttrs, d }));
      labelBox = { x: x + w * 0.14, y: y + h * 0.2, width: w * 0.72, height: h * 0.6 };
    } else if (style.ellipse === '1') {
      g.appendChild(el('ellipse', {
        ...commonShapeAttrs,
        cx: x + w / 2, cy: y + h / 2, rx: w / 2, ry: h / 2
      }));
    } else if (shape === 'parallelogram') {
      const offset = Math.min(24, w * 0.18);
      const pts = `${x + offset},${y} ${x + w},${y} ${x + w - offset},${y + h} ${x},${y + h}`;
      g.appendChild(el('polygon', { ...commonShapeAttrs, points: pts }));
      labelBox = { x: x + offset, y, width: Math.max(20, w - offset * 2), height: h };
    } else if (shape === 'hexagon') {
      const dx = Math.min(22, w * 0.18);
      const pts = `${x + dx},${y} ${x + w - dx},${y} ${x + w},${y + h / 2} ${x + w - dx},${y + h} ${x + dx},${y + h} ${x},${y + h / 2}`;
      g.appendChild(el('polygon', { ...commonShapeAttrs, points: pts }));
      labelBox = { x: x + dx, y, width: Math.max(20, w - dx * 2), height: h };
    } else if (shape === 'step') {
      const dx = Math.min(22, w * 0.18);
      const pts = `${x},${y} ${x + w - dx},${y} ${x + w},${y + h / 2} ${x + w - dx},${y + h} ${x},${y + h} ${x + dx},${y + h / 2}`;
      g.appendChild(el('polygon', { ...commonShapeAttrs, points: pts }));
      labelBox = { x: x + dx, y, width: Math.max(20, w - dx * 2), height: h };
    } else if (shape === 'triangle') {
      const pts = `${x + w / 2},${y} ${x + w},${y + h} ${x},${y + h}`;
      g.appendChild(el('polygon', { ...commonShapeAttrs, points: pts }));
      labelBox = { x: x + w * 0.16, y: y + h * 0.35, width: w * 0.68, height: h * 0.58 };
    } else if (shape === 'trapezoid') {
      const dx = Math.min(22, w * 0.18);
      const pts = `${x + dx},${y} ${x + w - dx},${y} ${x + w},${y + h} ${x},${y + h}`;
      g.appendChild(el('polygon', { ...commonShapeAttrs, points: pts }));
    } else if (shape === 'process') {
      const inset = Math.min(16, w * 0.12);
      g.appendChild(el('rect', { ...commonShapeAttrs, x, y, width: w, height: h, rx: 3, ry: 3 }));
      if (strokeAttr !== 'none') {
        g.appendChild(el('line', { x1: x + inset, y1: y, x2: x + inset, y2: y + h, stroke: strokeAttr, 'stroke-width': strokeWidth }));
        g.appendChild(el('line', { x1: x + w - inset, y1: y, x2: x + w - inset, y2: y + h, stroke: strokeAttr, 'stroke-width': strokeWidth }));
      }
      labelBox = { x: x + inset, y, width: Math.max(20, w - inset * 2), height: h };
    } else if (shape === 'card') {
      const fold = Math.min(18, Math.min(w, h) * 0.25);
      const d = `M ${x + fold} ${y} L ${x + w} ${y} L ${x + w} ${y + h} L ${x} ${y + h} L ${x} ${y + fold} Z`;
      g.appendChild(el('path', { ...commonShapeAttrs, d }));
    } else if (shape === 'cube') {
      const depth = Math.min(18, Math.min(w, h) * 0.22);
      const bodyD = `M ${x} ${y + depth} L ${x + depth} ${y} L ${x + w} ${y} L ${x + w} ${y + h - depth} L ${x + w - depth} ${y + h} L ${x} ${y + h} Z`;
      g.appendChild(el('path', { ...commonShapeAttrs, d: bodyD }));
      if (strokeAttr !== 'none') {
        g.appendChild(el('path', {
          d: `M ${x} ${y + depth} L ${x + w - depth} ${y + depth} L ${x + w} ${y} M ${x + w - depth} ${y + depth} L ${x + w - depth} ${y + h}`,
          fill: 'none', stroke: strokeAttr, 'stroke-width': Math.max(1, strokeWidth * 0.85)
        }));
      }
      labelBox = { x, y: y + depth, width: w - depth, height: h - depth };
    } else if (shape === 'callout') {
      const tailH = Math.min(18, h * 0.22);
      const bodyH = h - tailH;
      const r = 8;
      const d = `M ${x + r} ${y} L ${x + w - r} ${y} Q ${x + w} ${y} ${x + w} ${y + r} L ${x + w} ${y + bodyH - r} Q ${x + w} ${y + bodyH} ${x + w - r} ${y + bodyH} L ${x + w * 0.42} ${y + bodyH} L ${x + w * 0.26} ${y + h} L ${x + w * 0.28} ${y + bodyH} L ${x + r} ${y + bodyH} Q ${x} ${y + bodyH} ${x} ${y + bodyH - r} L ${x} ${y + r} Q ${x} ${y} ${x + r} ${y} Z`;
      g.appendChild(el('path', { ...commonShapeAttrs, d }));
      labelBox = { x, y, width: w, height: bodyH };
    } else if (shape === 'document') {
      const wave = Math.min(14, h * 0.18);
      const d = `M ${x} ${y} L ${x + w} ${y} L ${x + w} ${y + h - wave} Q ${x + w * 0.75} ${y + h - wave * 2}, ${x + w * 0.5} ${y + h - wave} T ${x} ${y + h - wave * 0.4} Z`;
      g.appendChild(el('path', { ...commonShapeAttrs, d }));
      labelBox = { x, y, width: w, height: h - wave };
    } else if (shape === 'note') {
      const fold = 16;
      const d = `M ${x} ${y} L ${x + w - fold} ${y} L ${x + w} ${y + fold} L ${x + w} ${y + h} L ${x} ${y + h} Z`;
      g.appendChild(el('path', { ...commonShapeAttrs, d }));
      if (strokeAttr !== 'none') {
        g.appendChild(el('path', {
          d: `M ${x + w - fold} ${y} L ${x + w - fold} ${y + fold} L ${x + w} ${y + fold}`,
          fill: 'rgba(15, 23, 42, 0.08)',
          stroke: strokeAttr,
          'stroke-width': Math.max(1, strokeWidth - 0.3)
        }));
      }
      labelBox = { x, y, width: w - 6, height: h };
    } else {
      const arcSize = parseFloat(style.arcSize || '14') || 14;
      const rx = style.rounded === '1'
        ? (arcSize >= 48 ? Math.min(w, h) / 2 : Math.min(24, Math.min(w, h) * (arcSize / 100)))
        : 2;
      g.appendChild(el('rect', { ...commonShapeAttrs, x, y, width: w, height: h, rx, ry: rx }));
    }

    const iconKey = style.topographIcon;
    if (iconKey && ICON_PATHS[iconKey] && w >= 88 && h >= 48) {
      const iconG = el('g', {
        transform: `translate(${x + 12}, ${y + (h - 20) / 2}) scale(0.84)`,
        color: stroke === 'none' ? '#334155' : stroke,
        'pointer-events': 'none'
      });
      iconG.innerHTML = ICON_PATHS[iconKey];
      g.appendChild(iconG);
      labelBox = {
        x: x + 32,
        y: labelBox.y,
        width: Math.max(24, labelBox.width - 34),
        height: labelBox.height
      };
    }

    const vLabelPos = style.verticalLabelPosition || 'middle';
    if (vLabelPos === 'top') {
      labelBox = { x: x - 20, y: y - 28, width: w + 40, height: 24 };
    } else if (vLabelPos === 'bottom') {
      labelBox = { x: x - 20, y: y + h + 4, width: w + 40, height: 24 };
    }

    const labelEl = createRichLabelElement(cell.value, labelBox, style, {
      fill: rawFill,
      isExternalLabel: vLabelPos !== 'middle',
      verticalAlign: vLabelPos === 'top' ? 'bottom' : (vLabelPos === 'bottom' ? 'top' : undefined),
      padX: 8,
      padY: 6
    });
    if (labelEl) g.appendChild(labelEl);
    return g;
  }

  function markerUrlFor(kind, side, hollow) {
    if (!kind || kind === 'none') return null;
    if (kind === 'diamond' && hollow) return `url(#wb-arrow-diamond-hollow-${side})`;
    if (['classic', 'block', 'open', 'diamond', 'oval'].includes(kind)) {
      return `url(#wb-arrow-${kind}-${side})`;
    }
    return `url(#wb-arrow-classic-${side})`;
  }

  function renderEdgeShape(cell, style) {
    const g = el('g', { 'data-cell-id': cell.id, style: 'cursor: pointer;' });
    const isDarkBackdrop = state.backdrop === 'dark';
    const stroke = style.strokeColor && style.strokeColor !== 'default'
      ? style.strokeColor
      : (isDarkBackdrop ? '#cbd5e1' : '#475569');
    const strokeWidth = parseFloat(style.strokeWidth || '1.5') || 1.5;
    const dashed = strokeDashArrayForStyle(style);
    const { d, labelPos } = computeEdgePath(cell);

    const endArrow = style.endArrow || 'classic';
    const startArrow = style.startArrow || 'none';
    const endHollow = style.endFill === '0';
    const startHollow = style.startFill === '0';

    const hitPath = el('path', {
      d,
      fill: 'none',
      stroke: 'transparent',
      'stroke-width': 16
    });
    const visPath = el('path', {
      d,
      fill: 'none',
      stroke: stroke === 'none' ? '#475569' : stroke,
      'stroke-width': strokeWidth,
      'stroke-dasharray': dashed,
      'stroke-linecap': 'round',
      'stroke-linejoin': 'round'
    });
    const mEnd = markerUrlFor(endArrow, 'end', endHollow);
    const mStart = markerUrlFor(startArrow, 'start', startHollow);
    if (mEnd) visPath.setAttribute('marker-end', mEnd);
    if (mStart) visPath.setAttribute('marker-start', mStart);

    g.appendChild(hitPath);
    g.appendChild(visPath);

    const edgeText = effectiveEdgeValue(cell);
    if (edgeText) {
      const fontSize = parseFloat(style.fontSize || '11') || 11;
      const lines = edgeText.split('\n');
      const maxChars = Math.max(...lines.map((l) => l.length));
      const padW = Math.max(32, maxChars * fontSize * 0.58 + 14);
      const padH = lines.length * fontSize * 1.28 + 6;
      g.appendChild(el('rect', {
        x: labelPos.x - padW / 2,
        y: labelPos.y - padH / 2,
        width: padW,
        height: padH,
        rx: 4,
        fill: isDarkBackdrop ? '#1e293b' : '#ffffff',
        'fill-opacity': 0.92,
        'pointer-events': 'none'
      }));
      const lbl = createRichLabelElement(edgeText, {
        x: labelPos.x - padW / 2,
        y: labelPos.y - padH / 2,
        width: padW,
        height: padH
      }, style, { isEdge: true, padX: 4, padY: 2 });
      if (lbl) g.appendChild(lbl);
    }
    return g;
  }

  function clearDynamicDefs() {
    Array.from(defsEl.querySelectorAll('[data-dynamic-def="1"]')).forEach((n) => n.remove());
  }

  function renderPageBackdrop() {
    pageLayer.innerHTML = '';
    if (!state.pageView) return;
    const isDark = state.backdrop === 'dark';
    pageLayer.appendChild(el('rect', {
      x: 0,
      y: 0,
      width: state.pageWidth,
      height: state.pageHeight,
      rx: 4,
      fill: isDark ? 'rgba(30, 41, 59, 0.35)' : 'rgba(255, 255, 255, 0.55)',
      stroke: isDark ? 'rgba(148, 163, 184, 0.32)' : 'rgba(15, 23, 42, 0.16)',
      'stroke-width': 1.2,
      'stroke-dasharray': '6 4',
      'pointer-events': 'none'
    }));
  }

  function renderAll() {
    clearDynamicDefs();
    renderPageBackdrop();
    itemsLayer.innerHTML = '';
    overlayLayer.innerHTML = '';

    // Sort outer containers first by ancestor depth, then normal vertices, then edges
    const sorted = state.cells
      .filter((c) => !isEdgeLabelVertex(c))
      .sort((a, b) => {
        if (a.kind === 'edge' && b.kind !== 'edge') return 1;
        if (b.kind === 'edge' && a.kind !== 'edge') return -1;
        const da = getParentChainDepth(a);
        const db = getParentChainDepth(b);
        if (da !== db) return da - db;
        const aSwim = parseStyle(a.style).swimlane === '1' || parseStyle(a.style).container === '1' ? 0 : 1;
        const bSwim = parseStyle(b.style).swimlane === '1' || parseStyle(b.style).container === '1' ? 0 : 1;
        return aSwim - bSwim;
      });

    for (const c of sorted) {
      const style = parseStyle(c.style);
      const node = c.kind === 'edge' ? renderEdgeShape(c, style) : renderVertexShape(c, style);
      itemsLayer.appendChild(node);
    }

    renderOverlayHandles();
    applyViewportTransform();
  }

  function renderOverlayHandles() {
    overlayLayer.innerHTML = '';

    const selectedVertices = [...state.selectedIds]
      .map(findCell)
      .filter((c) => c && c.kind === 'vertex' && !isEdgeLabelVertex(c));

    if (selectedVertices.length >= 2) {
      let gx1 = Infinity, gy1 = Infinity, gx2 = -Infinity, gy2 = -Infinity;
      for (const v of selectedVertices) {
        const r = getAbsoluteRect(v);
        gx1 = Math.min(gx1, r.x);
        gy1 = Math.min(gy1, r.y);
        gx2 = Math.max(gx2, r.x + r.width);
        gy2 = Math.max(gy2, r.y + r.height);
      }
      if (Number.isFinite(gx1)) {
        overlayLayer.appendChild(el('rect', {
          x: gx1 - 6,
          y: gy1 - 6,
          width: (gx2 - gx1) + 12,
          height: (gy2 - gy1) + 12,
          rx: 4,
          fill: 'rgba(14, 165, 233, 0.04)',
          stroke: '#0284c7',
          'stroke-width': 1.5,
          'stroke-dasharray': '5 3',
          'data-group-drag': '1',
          style: 'cursor: move;'
        }));
      }
    }

    for (const id of state.selectedIds) {
      const c = findCell(id);
      if (!c || isEdgeLabelVertex(c)) continue;
      if (c.kind === 'vertex') {
        const r = getAbsoluteRect(c);
        overlayLayer.appendChild(el('rect', {
          x: r.x - 2,
          y: r.y - 2,
          width: r.width + 4,
          height: r.height + 4,
          fill: 'none',
          stroke: '#0ea5e9',
          'stroke-width': 1.5,
          'stroke-dasharray': '4 3',
          'pointer-events': 'none'
        }));

        if (state.selectedIds.size === 1) {
          const handles = [
            { handle: 'nw', x: r.x, y: r.y, cursor: 'nwse-resize' },
            { handle: 'n', x: r.x + r.width / 2, y: r.y, cursor: 'ns-resize' },
            { handle: 'ne', x: r.x + r.width, y: r.y, cursor: 'nesw-resize' },
            { handle: 'e', x: r.x + r.width, y: r.y + r.height / 2, cursor: 'ew-resize' },
            { handle: 'se', x: r.x + r.width, y: r.y + r.height, cursor: 'nwse-resize' },
            { handle: 's', x: r.x + r.width / 2, y: r.y + r.height, cursor: 'ns-resize' },
            { handle: 'sw', x: r.x, y: r.y + r.height, cursor: 'nesw-resize' },
            { handle: 'w', x: r.x, y: r.y + r.height / 2, cursor: 'ew-resize' }
          ];
          for (const h of handles) {
            overlayLayer.appendChild(el('rect', {
              x: h.x - 4,
              y: h.y - 4,
              width: 8,
              height: 8,
              rx: 1.5,
              fill: '#ffffff',
              stroke: '#0284c7',
              'stroke-width': 1.5,
              'data-resize': h.handle,
              'data-cell-id': c.id,
              style: `cursor: ${h.cursor};`
            }));
          }
        }
      } else {
        const edgePath = computeEdgePath(c);
        const { p1, p2, pts, parentOff } = edgePath;
        if (state.selectedIds.size === 1) {
          const est = parseStyle(c.style);
          const isOrtho = est.edgeStyle === 'orthogonalEdgeStyle';
          for (let i = 0; i < pts.length - 1; i += 1) {
            const a = pts[i];
            const b = pts[i + 1];
            const len = Math.hypot(b.x - a.x, b.y - a.y);
            if (len < 22) continue;
            const mx = (a.x + b.x) / 2;
            const my = (a.y + b.y) / 2;
            const horiz = Math.abs(a.y - b.y) <= Math.abs(a.x - b.x);
            const cur = isOrtho ? (horiz ? 'ns-resize' : 'ew-resize') : 'move';
            overlayLayer.appendChild(el('rect', {
              x: mx - 4,
              y: my - 4,
              width: 8,
              height: 8,
              rx: 2,
              transform: `rotate(45 ${mx} ${my})`,
              fill: '#e0f2fe',
              stroke: '#0284c7',
              'stroke-width': 1.4,
              'data-edge-seg': String(i),
              'data-cell-id': c.id,
              style: `cursor: ${cur};`
            }));
          }

          (c.waypoints || []).forEach((wp, idx) => {
            const wx = wp.x + (parentOff ? parentOff.x : 0);
            const wy = wp.y + (parentOff ? parentOff.y : 0);
            overlayLayer.appendChild(el('circle', {
              cx: wx,
              cy: wy,
              r: 4.5,
              fill: '#38bdf8',
              stroke: '#ffffff',
              'stroke-width': 1.5,
              'data-edge-wp': String(idx),
              'data-cell-id': c.id,
              style: 'cursor: move;'
            }));
          });
        }
        overlayLayer.appendChild(el('circle', {
          cx: p1.x, cy: p1.y, r: 5.5,
          fill: '#ffffff', stroke: '#0284c7', 'stroke-width': 2,
          'data-edge-end': 'source', 'data-cell-id': c.id, style: 'cursor: crosshair;'
        }));
        overlayLayer.appendChild(el('circle', {
          cx: p2.x, cy: p2.y, r: 5.5,
          fill: '#ffffff', stroke: '#0284c7', 'stroke-width': 2,
          'data-edge-end': 'target', 'data-cell-id': c.id, style: 'cursor: crosshair;'
        }));
      }
    }

    if (state.interaction && state.interaction.mode === 'dragEdgeEnd' && state.interaction.snapPort) {
      const sp = state.interaction.snapPort;
      overlayLayer.appendChild(el('circle', {
        cx: sp.x, cy: sp.y, r: 7.5,
        fill: 'rgba(14, 165, 233, 0.25)',
        stroke: '#0284c7',
        'stroke-width': 2,
        'pointer-events': 'none'
      }));
    }

    // Connection ports when hovering/connecting or single-selected vertex
    const portTargetId = state.hoverCellId || (state.selectedIds.size === 1 ? [...state.selectedIds][0] : null);
    if (portTargetId && (state.tool === 'select' || state.tool === 'connect')) {
      const v = findCell(portTargetId);
      if (v && v.kind === 'vertex' && !isEdgeLabelVertex(v)) {
        const r = getAbsoluteRect(v);
        const ports = [
          { x: r.x + r.width / 2, y: r.y },
          { x: r.x + r.width, y: r.y + r.height / 2 },
          { x: r.x + r.width / 2, y: r.y + r.height },
          { x: r.x, y: r.y + r.height / 2 }
        ];
        ports.forEach((pt) => {
          overlayLayer.appendChild(el('circle', {
            cx: pt.x, cy: pt.y, r: 4.5,
            fill: '#38bdf8',
            stroke: '#ffffff',
            'stroke-width': 1.5,
            'data-port-cell': v.id,
            style: 'cursor: crosshair;'
          }));
        });
      }
    }
  }

  function applyViewportTransform() {
    viewportEl.setAttribute('transform', `translate(${state.panX}, ${state.panY}) scale(${state.scale})`);
  }

  function clientToWorld(clientX, clientY) {
    const rect = svgEl.getBoundingClientRect();
    return {
      x: (clientX - rect.left - state.panX) / state.scale,
      y: (clientY - rect.top - state.panY) / state.scale
    };
  }

  function worldToScreen(wx, wy) {
    const rect = svgEl.getBoundingClientRect();
    return {
      x: rect.left + state.panX + wx * state.scale,
      y: rect.top + state.panY + wy * state.scale
    };
  }

  // Contextual Style Bar & Host Selection Snapshot
  function buildSwatches(container, list, onPick) {
    container.innerHTML = '';
    for (const color of list) {
      const btn = document.createElement('button');
      btn.className = 'wb-swatch' + (color === 'none' ? ' none-swatch' : '');
      if (color !== 'none') btn.style.backgroundColor = color;
      btn.dataset.color = color;
      btn.title = color === 'none' ? 'Transparent / None' : color;
      btn.addEventListener('click', () => onPick(color));
      container.appendChild(btn);
    }
  }

  function buildSelectionSnapshot() {
    const selected = [...state.selectedIds].map(findCell).filter((c) => c && !isEdgeLabelVertex(c));
    const canvas = {
      gridEnabled: state.gridEnabled,
      gridSize: state.gridSize,
      snapToGrid: state.snapToGrid,
      guidesEnabled: state.guidesEnabled,
      pageView: state.pageView
    };
    if (selected.length === 0) {
      return {
        selectionCount: 0,
        hasVertex: false,
        hasEdge: false,
        canvas
      };
    }

    const first = selected[0];
    const hasVertex = selected.some((c) => c.kind === 'vertex');
    const hasEdge = selected.some((c) => c.kind === 'edge');
    const firstVertex = selected.find((c) => c.kind === 'vertex');
    const firstEdge = selected.find((c) => c.kind === 'edge');

    const st = parseStyle((firstVertex || first).style);
    const est = parseStyle((firstEdge || first).style);
    const textSt = parseStyle(first.style);

    const fontStyleBits = parseInt(textSt.fontStyle || '0', 10) || 0;
    const rawFill = st.fillColor && st.fillColor !== 'default' ? st.fillColor : (st.text === '1' ? 'none' : '#ffffff');
    const rawStroke = (hasEdge && !hasVertex ? est.strokeColor : st.strokeColor) || '#475569';
    const normalizedStroke = rawStroke === 'default' ? '#475569' : rawStroke;

    let dashStyle = 'solid';
    if ((hasEdge && !hasVertex ? est : st).dashed === '1') {
      const dp = (hasEdge && !hasVertex ? est : st).dashPattern || '';
      dashStyle = (dp.startsWith('1 ') || dp === 'dotted') ? 'dotted' : 'dashed';
    }

    const abs = selected.length === 1 && first.kind === 'vertex' ? getAbsoluteRect(first) : null;

    return {
      selectionCount: selected.length,
      selectedId: selected.length === 1 ? first.id : '',
      hasVertex,
      hasEdge,
      label: selected.length === 1 ? (first.kind === 'edge' ? effectiveEdgeValue(first) : (first.value || '')) : '',
      fillColor: rawFill,
      hasFill: rawFill !== 'none',
      gradientColor: st.gradientColor || '',
      hasGradient: Boolean(st.gradientColor && st.gradientColor !== 'none'),
      strokeColor: normalizedStroke,
      hasStroke: normalizedStroke !== 'none',
      strokeWidth: parseFloat((hasEdge && !hasVertex ? est.strokeWidth : st.strokeWidth) || '1.5') || 1.5,
      dashStyle,
      opacity: parseFloat(st.opacity || '100') || 100,
      rounded: st.rounded === '1',
      arcSize: parseFloat(st.arcSize || '14') || 14,
      shadow: st.shadow === '1',
      fontFamily: textSt.fontFamily || 'System',
      fontSize: parseFloat(textSt.fontSize || (first.kind === 'edge' ? '11' : '13')) || 13,
      fontColor: (textSt.fontColor && textSt.fontColor !== 'default') ? textSt.fontColor : '#0f172a',
      bold: (fontStyleBits & 1) !== 0,
      italic: (fontStyleBits & 2) !== 0,
      underline: (fontStyleBits & 4) !== 0,
      align: textSt.align || 'center',
      verticalAlign: textSt.verticalAlign || 'middle',
      verticalLabelPosition: textSt.verticalLabelPosition || (st.shape === 'umlActor' ? 'bottom' : 'middle'),
      edgeRoute: est.curved === '1' ? 'curved' : (est.edgeStyle === 'orthogonalEdgeStyle' ? 'orthogonal' : 'straight'),
      edgeRounded: est.rounded !== '0',
      startArrow: est.startArrow || 'none',
      endArrow: est.endArrow || 'classic',
      x: abs ? Math.round(abs.x) : 0,
      y: abs ? Math.round(abs.y) : 0,
      width: abs ? Math.round(abs.width) : 0,
      height: abs ? Math.round(abs.height) : 0,
      rotation: parseFloat(st.rotation || '0') || 0,
      canvas
    };
  }

  function emitSelectionChanged() {
    if (state.selectionEmitTimer) clearTimeout(state.selectionEmitTimer);
    state.selectionEmitTimer = setTimeout(() => {
      state.selectionEmitTimer = null;
      postMessage('whiteboardSelectionChanged', buildSelectionSnapshot());
    }, 30);
  }

  function updateStyleBar() {
    const selected = [...state.selectedIds].map(findCell).filter((c) => c && !isEdgeLabelVertex(c));
    if (selected.length === 0) {
      stylebarEl.classList.add('wb-hidden');
      return;
    }
    stylebarEl.classList.remove('wb-hidden');

    const hasVertex = selected.some((c) => c.kind === 'vertex');
    const hasEdge = selected.some((c) => c.kind === 'edge');
    fillControlsEl.classList.toggle('wb-hidden', !hasVertex);
    edgeControlsEl.classList.toggle('wb-hidden', !hasEdge);

    const firstStyle = parseStyle(selected[0].style);
    fillSwatchesEl.querySelectorAll('.wb-swatch').forEach((btn) => {
      btn.classList.toggle('active', (firstStyle.fillColor || '#ffffff') === btn.dataset.color);
    });
    strokeSwatchesEl.querySelectorAll('.wb-swatch').forEach((btn) => {
      btn.classList.toggle('active', (firstStyle.strokeColor || '#475569') === btn.dataset.color);
    });
    strokeWidthSel.value = String(parseFloat(firstStyle.strokeWidth || '1.5') || 1.5);
    dashedBtn.classList.toggle('active', firstStyle.dashed === '1');
    fontSizeSel.value = String(parseFloat(firstStyle.fontSize || (selected[0].kind === 'edge' ? '11' : '13')) || 13);

    if (hasEdge) {
      const firstEdge = selected.find((c) => c.kind === 'edge');
      const es = parseStyle(firstEdge.style);
      edgeRouteSel.value = es.curved === '1' ? 'curved' : (es.edgeStyle === 'orthogonalEdgeStyle' ? 'orthogonal' : 'straight');
      edgeArrowsSel.value = `${es.endArrow || 'classic'}-${es.startArrow || 'none'}`;
    }
  }

  function applyToSelected(mutator) {
    const selected = [...state.selectedIds].map(findCell).filter((c) => c && !isEdgeLabelVertex(c));
    if (selected.length === 0) return;
    selected.forEach(mutator);
    pushHistory();
    renderAll();
    updateStyleBar();
    emitSelectionChanged();
    scheduleEmitXML();
  }

  buildSwatches(fillSwatchesEl, FILL_SWATCHES, (color) => {
    applyToSelected((c) => {
      if (c.kind === 'vertex') setStyleProp(c, 'fillColor', color);
    });
  });

  buildSwatches(strokeSwatchesEl, STROKE_SWATCHES, (color) => {
    applyToSelected((c) => setStyleProp(c, 'strokeColor', color));
  });

  strokeWidthSel.addEventListener('change', () => {
    applyToSelected((c) => setStyleProp(c, 'strokeWidth', strokeWidthSel.value));
  });

  dashedBtn.addEventListener('click', () => {
    const active = dashedBtn.classList.contains('active');
    applyToSelected((c) => {
      setStyleProp(c, 'dashed', active ? null : '1');
      if (active) setStyleProp(c, 'dashPattern', null);
    });
  });

  fontSizeSel.addEventListener('change', () => {
    applyToSelected((c) => setStyleProp(c, 'fontSize', fontSizeSel.value));
  });

  if (editTextBtn) {
    editTextBtn.addEventListener('click', () => {
      const firstId = [...state.selectedIds][0];
      const cell = firstId ? findCell(firstId) : null;
      if (cell) startInlineEdit(cell);
    });
  }

  edgeRouteSel.addEventListener('change', () => {
    const val = edgeRouteSel.value;
    applyToSelected((c) => {
      if (c.kind !== 'edge') return;
      if (val === 'orthogonal') {
        setStyleProp(c, 'edgeStyle', 'orthogonalEdgeStyle');
        setStyleProp(c, 'curved', null);
      } else if (val === 'curved') {
        setStyleProp(c, 'edgeStyle', null);
        setStyleProp(c, 'curved', '1');
      } else {
        setStyleProp(c, 'edgeStyle', null);
        setStyleProp(c, 'curved', null);
      }
    });
  });

  edgeArrowsSel.addEventListener('change', () => {
    const [endA, startA] = edgeArrowsSel.value.split('-');
    applyToSelected((c) => {
      if (c.kind !== 'edge') return;
      setStyleProp(c, 'endArrow', endA);
      setStyleProp(c, 'startArrow', startA);
    });
  });

  // Left Stencil Palette
  function buildPalette(filterText) {
    paletteSectionsEl.innerHTML = '';
    const q = (filterText || '').trim().toLowerCase();

    for (const sec of STENCILS) {
      const matches = sec.items.filter((it) => !q || it.label.toLowerCase().includes(q) || it.value.toLowerCase().includes(q));
      if (matches.length === 0) continue;

      const secEl = document.createElement('div');
      secEl.className = 'wb-stencil-section';
      const titleEl = document.createElement('div');
      titleEl.className = 'wb-stencil-section-title';
      titleEl.textContent = sec.section;
      secEl.appendChild(titleEl);

      const grid = document.createElement('div');
      grid.className = 'wb-stencil-grid';
      for (const item of matches) {
        const card = document.createElement('button');
        card.className = 'wb-stencil-item';
        card.draggable = true;
        card.title = `Add ${item.label} (Click or Drag onto canvas)`;
        card.innerHTML = stencilPreviewSVG(item) + `<span>${item.label}</span>`;
        card.addEventListener('click', () => {
          const rect = svgEl.getBoundingClientRect();
          const center = clientToWorld(rect.left + rect.width / 2, rect.top + rect.height / 2);
          addItemFromStencil(item, center.x - item.width / 2, center.y - item.height / 2);
        });
        card.addEventListener('dragstart', (ev) => {
          ev.dataTransfer.setData('application/x-topograph-stencil', item.id);
          ev.dataTransfer.effectAllowed = 'copy';
        });
        grid.appendChild(card);
      }
      secEl.appendChild(grid);
      paletteSectionsEl.appendChild(secEl);
    }
  }

  function stencilPreviewSVG(item) {
    const st = parseStyle(item.style);
    const stroke = st.strokeColor && st.strokeColor !== 'none' ? st.strokeColor : 'currentColor';
    const fill = st.fillColor && st.fillColor !== 'none' ? st.fillColor : 'transparent';
    const icon = st.topographIcon && ICON_PATHS[st.topographIcon];
    if (icon) {
      return `<svg viewBox="0 0 24 24" style="color:${stroke}">${icon}</svg>`;
    }
    if (st.shape === 'umlActor') {
      return `<svg viewBox="0 0 28 22"><circle cx="14" cy="5.5" r="2.6" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/><path d="M14 8.2v6M9.5 10.5h9M14 14.2l-3.5 5.3M14 14.2l3.5 5.3" fill="none" stroke="${stroke}" stroke-width="1.5" stroke-linecap="round"/></svg>`;
    }
    if (st.rhombus === '1') {
      return `<svg viewBox="0 0 28 22"><polygon points="14,2 26,11 14,20 2,11" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/></svg>`;
    }
    if (st.shape === 'hexagon') {
      return `<svg viewBox="0 0 28 22"><polygon points="7,3 21,3 26,11 21,19 7,19 2,11" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/></svg>`;
    }
    if (st.shape === 'step') {
      return `<svg viewBox="0 0 28 22"><polygon points="2,4 21,4 26,11 21,18 2,18 7,11" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/></svg>`;
    }
    if (st.shape === 'callout') {
      return `<svg viewBox="0 0 28 22"><path d="M3 3h22v12H13l-4 4v-4H3z" fill="${fill}" stroke="${stroke}" stroke-width="1.5" stroke-linejoin="round"/></svg>`;
    }
    if (st.shape === 'cube') {
      return `<svg viewBox="0 0 28 22"><path d="M4 7l4-4h16v12l-4 4H4z" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/><path d="M4 7h16l4-4M20 7v12" fill="none" stroke="${stroke}" stroke-width="1.2"/></svg>`;
    }
    if (st.shape === 'process') {
      return `<svg viewBox="0 0 28 22"><rect x="3" y="4" width="22" height="14" rx="1.5" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/><path d="M7 4v14M21 4v14" stroke="${stroke}" stroke-width="1.3"/></svg>`;
    }
    if (st.ellipse === '1' || st.shape === 'cloud') {
      return `<svg viewBox="0 0 28 22"><ellipse cx="14" cy="11" rx="11" ry="8" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/></svg>`;
    }
    if (st.shape === 'cylinder3') {
      return `<svg viewBox="0 0 28 22"><ellipse cx="14" cy="5.5" rx="9" ry="3" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/><path d="M5 5.5v11c0 1.7 4 3 9 3s9-1.3 9-3v-11" fill="none" stroke="${stroke}" stroke-width="1.5"/></svg>`;
    }
    if (st.text === '1') {
      return `<svg viewBox="0 0 28 22"><text x="14" y="16" text-anchor="middle" font-size="14" font-weight="700" fill="currentColor">T</text></svg>`;
    }
    return `<svg viewBox="0 0 28 22"><rect x="3" y="4" width="22" height="14" rx="${st.rounded === '1' ? 4 : 1}" fill="${fill}" stroke="${stroke}" stroke-width="1.5" stroke-dasharray="${st.dashed === '1' ? '3 2' : 'none'}"/></svg>`;
  }

  function addItemFromStencil(stencil, worldX, worldY) {
    const x = snapValue(worldX);
    const y = snapValue(worldY);
    const cell = {
      id: makeCellId('item'),
      kind: 'vertex',
      parent: '1',
      value: stencil.value,
      style: stencil.style,
      x,
      y,
      width: stencil.width,
      height: stencil.height
    };
    state.cells.push(cell);
    state.selectedIds = new Set([cell.id]);
    setTool('select');
    pushHistory();
    renderAll();
    updateStyleBar();
    emitSelectionChanged();
    scheduleEmitXML();
    return cell;
  }

  paletteSearchEl.addEventListener('input', () => buildPalette(paletteSearchEl.value));
  paletteCollapseBtn.addEventListener('click', () => {
    paletteEl.classList.add('wb-collapsed');
    paletteExpandBtn.classList.remove('wb-hidden');
  });
  paletteExpandBtn.addEventListener('click', () => {
    paletteEl.classList.remove('wb-collapsed');
    paletteExpandBtn.classList.add('wb-hidden');
  });

  svgEl.addEventListener('dragover', (ev) => {
    ev.preventDefault();
    ev.dataTransfer.dropEffect = 'copy';
  });
  svgEl.addEventListener('drop', (ev) => {
    ev.preventDefault();
    const stencilId = ev.dataTransfer.getData('application/x-topograph-stencil');
    if (!stencilId) return;
    for (const sec of STENCILS) {
      const found = sec.items.find((it) => it.id === stencilId);
      if (found) {
        const pt = clientToWorld(ev.clientX, ev.clientY);
        addItemFromStencil(found, pt.x - found.width / 2, pt.y - found.height / 2);
        break;
      }
    }
  });

  // Inline Text Editing
  function startInlineEdit(cell, initialTypedChar) {
    if (!cell || isEdgeLabelVertex(cell)) return;
    commitInlineEdit();
    state.editingCellId = cell.id;
    state.interaction = null;

    const st = parseStyle(cell.style);
    const fontSize = Math.max(11, Math.min(28, (parseFloat(st.fontSize || (cell.kind === 'edge' ? '11' : '13')) || 13) * Math.max(0.85, state.scale)));
    const fontStyleBits = parseInt(st.fontStyle || '0', 10) || 0;
    const align = st.align || 'center';

    let leftPx, topPx, w, h;
    if (cell.kind === 'vertex') {
      const r = getAbsoluteRect(cell);
      const sc = worldToScreen(r.x, r.y);
      const sw = r.width * state.scale;
      const sh = r.height * state.scale;
      w = Math.max(120, Math.min(460, sw));
      if (st.swimlane === '1') {
        h = Math.max(32, Math.min(48, sh * 0.3));
        leftPx = sc.x + Math.max(0, (sw - w) / 2);
        topPx = sc.y;
      } else if (st.shape === 'umlActor') {
        w = Math.max(130, sw + 44);
        h = 44;
        leftPx = sc.x - (w - sw) / 2;
        topPx = sc.y + sh + 2;
      } else {
        h = Math.max(36, Math.min(200, sh));
        leftPx = sc.x + Math.max(0, (sw - w) / 2);
        topPx = sc.y + Math.max(0, (sh - h) / 2);
      }
    } else {
      const { labelPos } = computeEdgePath(cell);
      const sc = worldToScreen(labelPos.x, labelPos.y);
      w = 156;
      h = 40;
      leftPx = sc.x - w / 2;
      topPx = sc.y - h / 2;
    }

    const stageRect = document.getElementById('wb-stage').getBoundingClientRect();
    const clampedLeft = Math.max(8, Math.min(stageRect.width - w - 8, leftPx - stageRect.left));
    const clampedTop = Math.max(8, Math.min(stageRect.height - h - 8, topPx - stageRect.top));

    inlineEditor.style.left = `${clampedLeft}px`;
    inlineEditor.style.top = `${clampedTop}px`;
    inlineEditor.style.width = `${w}px`;
    inlineEditor.style.height = `${h}px`;
    inlineEditor.style.fontFamily = resolveFontFamily(st.fontFamily);
    inlineEditor.style.fontSize = `${Math.round(fontSize)}px`;
    inlineEditor.style.fontWeight = (fontStyleBits & 1) ? '700' : '400';
    inlineEditor.style.fontStyle = (fontStyleBits & 2) ? 'italic' : 'normal';
    inlineEditor.style.textAlign = align;

    const currentText = cell.kind === 'edge' ? effectiveEdgeValue(cell) : (cell.value || '');
    inlineEditor.value = initialTypedChar !== undefined ? initialTypedChar : currentText;
    inlineEditor.classList.remove('wb-hidden');

    requestAnimationFrame(() => {
      inlineEditor.focus();
      if (initialTypedChar !== undefined) {
        inlineEditor.setSelectionRange(inlineEditor.value.length, inlineEditor.value.length);
      } else {
        inlineEditor.select();
      }
    });
  }

  function commitInlineEdit() {
    if (!state.editingCellId) return;
    const cell = findCell(state.editingCellId);
    const nextVal = inlineEditor.value;
    state.editingCellId = null;
    inlineEditor.classList.add('wb-hidden');
    if (cell) {
      let changed = false;
      if (cell.kind === 'edge') {
        const lblChild = state.cells.find((c) => c.kind === 'vertex' && c.parent === cell.id && isEdgeLabelVertex(c));
        if (lblChild) {
          if (lblChild.value !== nextVal) {
            lblChild.value = nextVal;
            changed = true;
          }
        } else if (cell.value !== nextVal) {
          cell.value = nextVal;
          changed = true;
        }
      } else if (cell.value !== nextVal) {
        cell.value = nextVal;
        changed = true;
      }
      if (changed) {
        pushHistory();
        renderAll();
        updateStyleBar();
        emitSelectionChanged();
        scheduleEmitXML();
      }
    }
  }

  inlineEditor.addEventListener('blur', commitInlineEdit);
  inlineEditor.addEventListener('keydown', (ev) => {
    if (ev.key === 'Escape') {
      state.editingCellId = null;
      inlineEditor.classList.add('wb-hidden');
      ev.stopPropagation();
    } else if (ev.key === 'Enter' && !ev.shiftKey && !ev.metaKey && !ev.ctrlKey) {
      ev.preventDefault();
      commitInlineEdit();
    }
  });

  // Tools & Toolbar Buttons
  function setTool(tool) {
    state.tool = tool;
    document.querySelectorAll('#wb-tool-group .wb-tool-btn').forEach((btn) => {
      btn.classList.toggle('active', btn.dataset.tool === tool);
    });
    svgEl.style.cursor = tool === 'pan' ? 'grab' : (tool === 'select' ? 'default' : 'crosshair');
  }

  document.querySelectorAll('#wb-tool-group .wb-tool-btn').forEach((btn) => {
    btn.addEventListener('click', () => setTool(btn.dataset.tool));
  });

  document.getElementById('wb-undo').addEventListener('click', undo);
  document.getElementById('wb-redo').addEventListener('click', redo);

  function duplicateSelection() {
    const selectedVertices = [...state.selectedIds].map(findCell).filter((c) => c && c.kind === 'vertex' && !isEdgeLabelVertex(c));
    if (selectedVertices.length === 0) return;
    const newIds = new Set();
    for (const v of selectedVertices) {
      const copy = JSON.parse(JSON.stringify(v));
      copy.id = makeCellId('item');
      copy.parent = '1';
      const abs = getAbsoluteRect(v);
      copy.x = abs.x + 24;
      copy.y = abs.y + 24;
      state.cells.push(copy);
      newIds.add(copy.id);
    }
    state.selectedIds = newIds;
    pushHistory();
    renderAll();
    updateStyleBar();
    emitSelectionChanged();
    scheduleEmitXML();
  }

  function deleteSelection() {
    if (state.selectedIds.size === 0) return;
    const doomed = new Set(state.selectedIds);
    state.cells = state.cells.filter((c) => {
      if (doomed.has(c.id) || isDescendantOf(c, doomed)) return false;
      if (c.kind === 'edge' && (doomed.has(c.source) || doomed.has(c.target))) return false;
      return true;
    });
    state.selectedIds.clear();
    pushHistory();
    renderAll();
    updateStyleBar();
    emitSelectionChanged();
    scheduleEmitXML();
  }

  function reorderSelection(front, extreme = false) {
    if (state.selectedIds.size === 0) return;
    if (extreme) {
      const picked = state.cells.filter((c) => state.selectedIds.has(c.id));
      const rest = state.cells.filter((c) => !state.selectedIds.has(c.id));
      state.cells = front ? [...rest, ...picked] : [...picked, ...rest];
    } else {
      const arr = [...state.cells];
      if (front) {
        for (let i = arr.length - 2; i >= 0; i -= 1) {
          if (state.selectedIds.has(arr[i].id) && !state.selectedIds.has(arr[i + 1].id)) {
            [arr[i], arr[i + 1]] = [arr[i + 1], arr[i]];
          }
        }
      } else {
        for (let i = 1; i < arr.length; i += 1) {
          if (state.selectedIds.has(arr[i].id) && !state.selectedIds.has(arr[i - 1].id)) {
            [arr[i], arr[i - 1]] = [arr[i - 1], arr[i]];
          }
        }
      }
      state.cells = arr;
    }
    pushHistory();
    renderAll();
    scheduleEmitXML();
  }

  document.getElementById('wb-duplicate').addEventListener('click', duplicateSelection);
  document.getElementById('wb-delete').addEventListener('click', deleteSelection);
  document.getElementById('wb-front').addEventListener('click', () => reorderSelection(true, true));
  document.getElementById('wb-back').addEventListener('click', () => reorderSelection(false, true));
  snapBtn.addEventListener('click', () => {
    state.snapToGrid = !state.snapToGrid;
    snapBtn.classList.toggle('active', state.snapToGrid);
    emitSelectionChanged();
    postMessage('whiteboardCanvasOptionsChanged', { snapToGrid: state.snapToGrid });
  });

  // Hit Testing Helpers (handles nested containers & edges cleanly)
  function distToSegmentSq(p, a, b) {
    const dx = b.x - a.x;
    const dy = b.y - a.y;
    const lenSq = dx * dx + dy * dy;
    if (lenSq === 0) return (p.x - a.x) ** 2 + (p.y - a.y) ** 2;
    let t = ((p.x - a.x) * dx + (p.y - a.y) * dy) / lenSq;
    t = Math.max(0, Math.min(1, t));
    const px = a.x + t * dx;
    const py = a.y + t * dy;
    return (p.x - px) ** 2 + (p.y - py) ** 2;
  }

  function vertexAtPoint(pt, excludeIds) {
    const ordered = state.cells
      .filter((c) => c.kind === 'vertex' && !isEdgeLabelVertex(c) && (!excludeIds || !excludeIds.has(c.id)))
      .sort((a, b) => getParentChainDepth(a) - getParentChainDepth(b));
    for (let i = ordered.length - 1; i >= 0; i -= 1) {
      const c = ordered[i];
      const r = getAbsoluteRect(c);
      if (pt.x >= r.x && pt.x <= r.x + r.width && pt.y >= r.y && pt.y <= r.y + r.height) {
        return c;
      }
    }
    return null;
  }

  function cellAtPoint(pt) {
    const tolSq = (10 / Math.max(0.5, state.scale)) ** 2;
    for (let i = state.cells.length - 1; i >= 0; i -= 1) {
      const c = state.cells[i];
      if (c.kind !== 'edge') continue;
      const { pts } = computeEdgePath(c);
      for (let j = 1; j < pts.length; j += 1) {
        if (distToSegmentSq(pt, pts[j - 1], pts[j]) <= tolSq) return c;
      }
    }
    return vertexAtPoint(pt);
  }

  // Smart Alignment Guides
  function renderSmartGuides(draggedIds) {
    guidesLayer.innerHTML = '';
    if (!state.guidesEnabled) return;
    const moving = [...draggedIds].map(findCell).filter((c) => c && c.kind === 'vertex');
    if (moving.length !== 1) return;

    const m = moving[0];
    const mr = getAbsoluteRect(m);
    const mCx = mr.x + mr.width / 2;
    const mCy = mr.y + mr.height / 2;
    const mRight = mr.x + mr.width;
    const mBottom = mr.y + mr.height;
    const tol = 6;
    const matchesX = [];
    const matchesY = [];

    for (const other of state.cells) {
      if (other.kind !== 'vertex' || isEdgeLabelVertex(other) || draggedIds.has(other.id)) continue;
      const or = getAbsoluteRect(other);
      const oCx = or.x + or.width / 2;
      const oCy = or.y + or.height / 2;
      const oRight = or.x + or.width;
      const oBottom = or.y + or.height;

      for (const [mv, ov] of [[mr.x, or.x], [mr.x, oRight], [mCx, oCx], [mRight, or.x], [mRight, oRight]]) {
        if (Math.abs(mv - ov) <= tol) matchesX.push({ x: ov, yMin: Math.min(mr.y, or.y) - 18, yMax: Math.max(mBottom, oBottom) + 18 });
      }
      for (const [mv, ov] of [[mr.y, or.y], [mr.y, oBottom], [mCy, oCy], [mBottom, or.y], [mBottom, oBottom]]) {
        if (Math.abs(mv - ov) <= tol) matchesY.push({ y: ov, xMin: Math.min(mr.x, or.x) - 18, xMax: Math.max(mRight, oRight) + 18 });
      }
    }

    matchesX.slice(0, 3).forEach((g) => {
      guidesLayer.appendChild(el('line', {
        x1: g.x, y1: g.yMin, x2: g.x, y2: g.yMax,
        stroke: '#f43f5e', 'stroke-width': 1, 'stroke-dasharray': '4 3', 'pointer-events': 'none'
      }));
    });
    matchesY.slice(0, 3).forEach((g) => {
      guidesLayer.appendChild(el('line', {
        x1: g.xMin, y1: g.y, x2: g.xMax, y2: g.y,
        stroke: '#f43f5e', 'stroke-width': 1, 'stroke-dasharray': '4 3', 'pointer-events': 'none'
      }));
    });
  }

  // Laser Trail Loop
  function addLaserPoint(x, y, newStroke) {
    const now = performance.now();
    if (newStroke || state.laserStrokes.length === 0) {
      state.laserStrokes.push({ points: [{ x, y, t: now }] });
    } else {
      state.laserStrokes[state.laserStrokes.length - 1].points.push({ x, y, t: now });
    }
    if (!state.laserRaf) {
      state.laserRaf = requestAnimationFrame(renderLaserFrame);
    }
  }

  function renderLaserFrame() {
    const now = performance.now();
    const maxAge = 950;
    laserLayer.innerHTML = '';
    let anyAlive = false;

    for (const stroke of state.laserStrokes) {
      stroke.points = stroke.points.filter((p) => now - p.t < maxAge);
      if (stroke.points.length < 2) continue;
      anyAlive = true;
      for (let i = 1; i < stroke.points.length; i += 1) {
        const p0 = stroke.points[i - 1];
        const p1 = stroke.points[i];
        const life = Math.max(0, 1 - (now - p1.t) / maxAge);
        laserLayer.appendChild(el('line', {
          x1: p0.x, y1: p0.y, x2: p1.x, y2: p1.y,
          stroke: '#ef4444',
          'stroke-width': 4 * life + 1.5,
          'stroke-linecap': 'round',
          opacity: life * 0.9
        }));
      }
      const head = stroke.points[stroke.points.length - 1];
      const headLife = Math.max(0, 1 - (now - head.t) / maxAge);
      laserLayer.appendChild(el('circle', {
        cx: head.x, cy: head.y, r: 6,
        fill: '#ef4444',
        opacity: headLife
      }));
    }

    state.laserStrokes = state.laserStrokes.filter((s) => s.points.length > 0);
    if (anyAlive) {
      state.laserRaf = requestAnimationFrame(renderLaserFrame);
    } else {
      state.laserRaf = null;
    }
  }

  function beginEdgeSegmentDrag(pointerId, edge, segIndex, worldPt) {
    const st = parseStyle(edge.style);
    const isOrtho = st.edgeStyle === 'orthogonalEdgeStyle';
    const off = getAbsoluteOffset(edge);
    const { pts } = computeEdgePath(edge);
    if (!pts || pts.length < 2) return;

    const idx = Math.max(0, Math.min(pts.length - 2, segIndex));
    if (pointerId !== null && pointerId !== undefined) {
      try { svgEl.setPointerCapture(pointerId); } catch (_) {}
    }

    if (isOrtho) {
      const a = pts[idx];
      const b = pts[idx + 1];
      const segHorizontal = Math.abs(a.y - b.y) <= Math.abs(a.x - b.x);
      let workingPts = pts.map((p) => ({ x: p.x, y: p.y }));
      let segAIndex = idx;
      let segBIndex = idx + 1;

      if (workingPts.length === 2) {
        // Straight 2-point segment: create a U-detour offset so dragging bends it cleanly
        const p0 = workingPts[0];
        const p1 = workingPts[1];
        if (segHorizontal) {
          const x1 = p0.x + (p1.x - p0.x) * 0.25;
          const x2 = p0.x + (p1.x - p0.x) * 0.75;
          workingPts = [p0, { x: x1, y: p0.y }, { x: x1, y: p0.y }, { x: x2, y: p0.y }, { x: x2, y: p0.y }, p1];
          segAIndex = 2;
          segBIndex = 3;
        } else {
          const y1 = p0.y + (p1.y - p0.y) * 0.25;
          const y2 = p0.y + (p1.y - p0.y) * 0.75;
          workingPts = [p0, { x: p0.x, y: y1 }, { x: p0.x, y: y1 }, { x: p0.x, y: y2 }, { x: p0.x, y: y2 }, p1];
          segAIndex = 2;
          segBIndex = 3;
        }
      } else if (segAIndex === 0) {
        const p0 = workingPts[0];
        const p1 = workingPts[1];
        const stub = segHorizontal
          ? { x: p0.x + (p1.x >= p0.x ? 24 : -24), y: p0.y }
          : { x: p0.x, y: p0.y + (p1.y >= p0.y ? 24 : -24) };
        workingPts.splice(1, 0, { x: stub.x, y: stub.y }, { x: stub.x, y: stub.y });
        segAIndex = 2;
        segBIndex = 3;
      } else if (segBIndex === workingPts.length - 1) {
        const prev = workingPts[segAIndex];
        const last = workingPts[segBIndex];
        const stub = segHorizontal
          ? { x: last.x + (prev.x >= last.x ? 24 : -24), y: last.y }
          : { x: last.x, y: last.y + (prev.y >= last.y ? 24 : -24) };
        workingPts.splice(segBIndex, 0, { x: stub.x, y: stub.y }, { x: stub.x, y: stub.y });
        segBIndex = segAIndex + 1;
      }

      const origAxisVal = segHorizontal ? workingPts[segAIndex].y : workingPts[segAIndex].x;
      state.interaction = {
        mode: 'dragEdgeSeg',
        cellId: edge.id,
        isOrthogonal: true,
        segHorizontal,
        origPts: workingPts,
        segAIndex,
        segBIndex,
        origAxisVal,
        startPt: worldPt,
        parentOff: off,
        moved: false
      };
    } else {
      // Straight or curved edge: insert waypoint at segment midpoint and drag it
      const existing = (edge.waypoints || []).map((wp) => ({ x: wp.x, y: wp.y }));
      const insertAt = Math.min(idx, existing.length);
      const midAbs = { x: (pts[idx].x + pts[idx + 1].x) / 2, y: (pts[idx].y + pts[idx + 1].y) / 2 };
      const midRel = { x: midAbs.x - off.x, y: midAbs.y - off.y };
      existing.splice(insertAt, 0, midRel);
      state.interaction = {
        mode: 'dragEdgeSeg',
        cellId: edge.id,
        isOrthogonal: false,
        baseWaypoints: existing,
        wpIndex: insertAt,
        origWp: midAbs,
        startPt: worldPt,
        parentOff: off,
        moved: false
      };
    }
  }

  function beginMoveInteraction(pointerId, worldPt, anchorCell, pendingNarrowToId) {
    const origPositions = {};
    let anchorOrig = null;
    const anchorId = (anchorCell && anchorCell.kind === 'vertex' && !isDescendantOf(anchorCell, state.selectedIds))
      ? anchorCell.id
      : null;

    for (const sid of state.selectedIds) {
      const sc = findCell(sid);
      if (sc && sc.kind === 'vertex' && !isEdgeLabelVertex(sc) && !isDescendantOf(sc, state.selectedIds)) {
        origPositions[sid] = { x: sc.x, y: sc.y };
        if (!anchorOrig && (!anchorId || sid === anchorId)) {
          anchorOrig = { id: sid, x: sc.x, y: sc.y };
        }
      }
    }

    const origEdgePoints = {};
    for (const c of state.cells) {
      if (c.kind !== 'edge') continue;
      const edgeSelected = state.selectedIds.has(c.id);
      const bothEndpointsSelected = c.source && c.target && state.selectedIds.has(c.source) && state.selectedIds.has(c.target);
      if (!edgeSelected && !bothEndpointsSelected) continue;
      if (isDescendantOf(c, state.selectedIds)) continue;
      origEdgePoints[c.id] = {
        sourcePoint: !c.source && c.sourcePoint ? { x: c.sourcePoint.x, y: c.sourcePoint.y } : null,
        targetPoint: !c.target && c.targetPoint ? { x: c.targetPoint.x, y: c.targetPoint.y } : null,
        waypoints: (c.waypoints || []).map((wp) => ({ x: wp.x, y: wp.y }))
      };
    }

    if (pointerId !== null && pointerId !== undefined) {
      try { svgEl.setPointerCapture(pointerId); } catch (_) {}
    }
    state.interaction = {
      mode: 'move',
      startPt: worldPt,
      origPositions,
      origEdgePoints,
      anchorOrig,
      pendingNarrowToId: pendingNarrowToId || null,
      moved: false
    };
  }

  // Pointer Events on SVG Canvas
  svgEl.addEventListener('pointerdown', (ev) => {
    commitInlineEdit();
    if (ev.button === 1 || (ev.button === 0 && (state.tool === 'pan' || state.spaceHeld))) {
      svgEl.setPointerCapture(ev.pointerId);
      state.interaction = {
        mode: 'pan',
        startX: ev.clientX,
        startY: ev.clientY,
        origPanX: state.panX,
        origPanY: state.panY
      };
      svgEl.style.cursor = 'grabbing';
      return;
    }
    if (ev.button !== 0) return;

    const worldPt = clientToWorld(ev.clientX, ev.clientY);

    if (state.tool === 'laser') {
      svgEl.setPointerCapture(ev.pointerId);
      state.interaction = { mode: 'laser' };
      addLaserPoint(worldPt.x, worldPt.y, true);
      return;
    }

    if (state.tool === 'pen') {
      svgEl.setPointerCapture(ev.pointerId);
      state.interaction = { mode: 'pen', points: [worldPt] };
      return;
    }

    if (state.tool === 'text') {
      const textStencil = STENCILS[0].items.find((it) => it.id === 'text') || STENCILS[0].items[0];
      const box = addItemFromStencil(textStencil, worldPt.x - 60, worldPt.y - 16);
      startInlineEdit(box);
      return;
    }

    if (state.tool === 'sticky') {
      const stickyStencil = STENCILS[0].items.find((it) => it.id === 'sticky') || STENCILS[0].items[0];
      const note = addItemFromStencil(stickyStencil, worldPt.x - 78, worldPt.y - 56);
      startInlineEdit(note);
      return;
    }

    // Check resize handle
    const resizeTarget = ev.target.closest('[data-resize]');
    if (resizeTarget) {
      const cell = findCell(resizeTarget.getAttribute('data-cell-id'));
      if (cell) {
        svgEl.setPointerCapture(ev.pointerId);
        state.interaction = {
          mode: 'resize',
          cellId: cell.id,
          handle: resizeTarget.getAttribute('data-resize'),
          startPt: worldPt,
          orig: { x: cell.x, y: cell.y, width: cell.width, height: cell.height }
        };
        return;
      }
    }

    // Check edge waypoint handle
    const edgeWpTarget = ev.target.closest('[data-edge-wp]');
    if (edgeWpTarget) {
      const edge = findCell(edgeWpTarget.getAttribute('data-cell-id'));
      const wpIndex = parseInt(edgeWpTarget.getAttribute('data-edge-wp'), 10);
      if (edge && Number.isFinite(wpIndex) && edge.waypoints && edge.waypoints[wpIndex]) {
        if (ev.altKey || ev.detail >= 2) {
          edge.waypoints.splice(wpIndex, 1);
          pushHistory();
          renderAll();
          emitSelectionChanged();
          scheduleEmitXML();
          return;
        }
        try { svgEl.setPointerCapture(ev.pointerId); } catch (_) {}
        state.interaction = {
          mode: 'dragEdgeWp',
          cellId: edge.id,
          wpIndex,
          parentOff: getAbsoluteOffset(edge),
          moved: false
        };
        return;
      }
    }

    // Check edge segment handle
    const edgeSegTarget = ev.target.closest('[data-edge-seg]');
    if (edgeSegTarget) {
      const edge = findCell(edgeSegTarget.getAttribute('data-cell-id'));
      const segIndex = parseInt(edgeSegTarget.getAttribute('data-edge-seg'), 10);
      if (edge && Number.isFinite(segIndex)) {
        beginEdgeSegmentDrag(ev.pointerId, edge, segIndex, worldPt);
        return;
      }
    }

    // Check edge endpoint handle
    const edgeEndTarget = ev.target.closest('[data-edge-end]');
    if (edgeEndTarget) {
      const cell = findCell(edgeEndTarget.getAttribute('data-cell-id'));
      if (cell) {
        try { svgEl.setPointerCapture(ev.pointerId); } catch (_) {}
        state.interaction = {
          mode: 'dragEdgeEnd',
          cellId: cell.id,
          endType: edgeEndTarget.getAttribute('data-edge-end'),
          snapPort: null
        };
        return;
      }
    }

    // Check connection port or connect tool
    const portTarget = ev.target.closest('[data-port-cell]');
    if (portTarget || state.tool === 'connect') {
      const sourceVertex = portTarget ? findCell(portTarget.getAttribute('data-port-cell')) : vertexAtPoint(worldPt);
      svgEl.setPointerCapture(ev.pointerId);
      state.interaction = {
        mode: 'connect',
        sourceId: sourceVertex ? sourceVertex.id : null,
        startPt: worldPt,
        currentPt: worldPt
      };
      return;
    }

    // Check existing item hit (DOM target or geometric fallback)
    const domCellEl = ev.target.closest('[data-cell-id]');
    const cell = domCellEl ? findCell(domCellEl.getAttribute('data-cell-id')) : cellAtPoint(worldPt);
    const groupDragTarget = ev.target.closest('[data-group-drag]');
    const now = performance.now();

    if (cell) {
      const isDoubleClick = !ev.shiftKey && (
        ev.detail >= 2 ||
        (state.lastClick.cellId === cell.id &&
          now - state.lastClick.time < 380 &&
          Math.hypot(ev.clientX - state.lastClick.x, ev.clientY - state.lastClick.y) < 10)
      );
      state.lastClick = { cellId: cell.id, x: ev.clientX, y: ev.clientY, time: now };

      if (isDoubleClick) {
        state.selectedIds = new Set([cell.id]);
        renderOverlayHandles();
        updateStyleBar();
        emitSelectionChanged();
        startInlineEdit(cell);
        return;
      }

      if (ev.shiftKey) {
        if (state.selectedIds.has(cell.id)) state.selectedIds.delete(cell.id);
        else state.selectedIds.add(cell.id);
        renderOverlayHandles();
        updateStyleBar();
        emitSelectionChanged();
        return;
      }

      const wasAlreadyMultiSelected = state.selectedIds.size > 1 && state.selectedIds.has(cell.id);
      if (!state.selectedIds.has(cell.id)) {
        state.selectedIds = new Set([cell.id]);
        renderOverlayHandles();
        updateStyleBar();
        emitSelectionChanged();
      }

      const hasMovableVertex = [...state.selectedIds].some((sid) => {
        const sc = findCell(sid);
        return sc && sc.kind === 'vertex' && !isEdgeLabelVertex(sc);
      });
      if (cell.kind === 'vertex' || wasAlreadyMultiSelected || hasMovableVertex) {
        beginMoveInteraction(
          ev.pointerId,
          worldPt,
          cell.kind === 'vertex' ? cell : null,
          wasAlreadyMultiSelected ? cell.id : null
        );
      } else if (cell.kind === 'edge') {
        if (!cell.source && !cell.target) {
          // Completely free-floating arrow: drag entire arrow cleanly
          try { svgEl.setPointerCapture(ev.pointerId); } catch (_) {}
          state.interaction = {
            mode: 'move',
            startPt: worldPt,
            origPositions: {},
            origEdgePoints: {
              [cell.id]: {
                sourcePoint: cell.sourcePoint ? { x: cell.sourcePoint.x, y: cell.sourcePoint.y } : { x: 100, y: 100 },
                targetPoint: cell.targetPoint ? { x: cell.targetPoint.x, y: cell.targetPoint.y } : { x: 240, y: 100 },
                waypoints: (cell.waypoints || []).map((wp) => ({ x: wp.x, y: wp.y }))
              }
            },
            anchorOrig: cell.sourcePoint ? { x: cell.sourcePoint.x, y: cell.sourcePoint.y } : null,
            pendingNarrowToId: null,
            moved: false
          };
        } else {
          // Attached arrow: clicking & dragging directly on a segment slides that segment
          const { pts } = computeEdgePath(cell);
          let bestSeg = 0;
          let bestDist = Infinity;
          for (let i = 0; i < pts.length - 1; i += 1) {
            const dSq = distToSegmentSq(worldPt, pts[i], pts[i + 1]);
            if (dSq < bestDist) {
              bestDist = dSq;
              bestSeg = i;
            }
          }
          beginEdgeSegmentDrag(ev.pointerId, cell, bestSeg, worldPt);
        }
      }
      return;
    }

    if (groupDragTarget && !ev.shiftKey && state.selectedIds.size > 1) {
      beginMoveInteraction(ev.pointerId, worldPt, null, null);
      return;
    }

    state.lastClick = { cellId: null, x: ev.clientX, y: ev.clientY, time: now };

    // Empty canvas click -> marquee selection
    if (!ev.shiftKey && state.selectedIds.size > 0) {
      state.selectedIds.clear();
      renderOverlayHandles();
      updateStyleBar();
      emitSelectionChanged();
    }
    svgEl.setPointerCapture(ev.pointerId);
    state.interaction = {
      mode: 'marquee',
      startPt: worldPt,
      currentPt: worldPt
    };
  });

  svgEl.addEventListener('pointermove', (ev) => {
    const worldPt = clientToWorld(ev.clientX, ev.clientY);

    if (!state.interaction) {
      const hoverTarget = ev.target.closest('[data-cell-id], [data-port-cell]');
      const nextHover = hoverTarget ? (hoverTarget.getAttribute('data-port-cell') || hoverTarget.getAttribute('data-cell-id')) : null;
      if (nextHover !== state.hoverCellId) {
        state.hoverCellId = nextHover;
        renderOverlayHandles();
      }
      return;
    }

    const inter = state.interaction;
    if (inter.mode === 'pan') {
      state.panX = inter.origPanX + (ev.clientX - inter.startX);
      state.panY = inter.origPanY + (ev.clientY - inter.startY);
      applyViewportTransform();
      return;
    }

    if (inter.mode === 'laser') {
      addLaserPoint(worldPt.x, worldPt.y, false);
      return;
    }

    if (inter.mode === 'pen') {
      inter.points.push(worldPt);
      overlayLayer.innerHTML = '';
      const d = inter.points.map((p, idx) => `${idx === 0 ? 'M' : 'L'} ${p.x} ${p.y}`).join(' ');
      overlayLayer.appendChild(el('path', {
        d,
        fill: 'none',
        stroke: state.backdrop === 'dark' ? '#38bdf8' : '#0284c7',
        'stroke-width': 2.5,
        'stroke-linecap': 'round',
        'stroke-linejoin': 'round'
      }));
      return;
    }

    if (inter.mode === 'move') {
      const dx = worldPt.x - inter.startPt.x;
      const dy = worldPt.y - inter.startPt.y;
      if (Math.abs(dx) > 2 || Math.abs(dy) > 2) inter.moved = true;
      let stepDx = Math.round(dx);
      let stepDy = Math.round(dy);
      if (inter.anchorOrig) {
        stepDx = snapValue(inter.anchorOrig.x + dx) - inter.anchorOrig.x;
        stepDy = snapValue(inter.anchorOrig.y + dy) - inter.anchorOrig.y;
      }
      Object.entries(inter.origPositions).forEach(([id, orig]) => {
        const c = findCell(id);
        if (c) {
          c.x = orig.x + stepDx;
          c.y = orig.y + stepDy;
        }
      });
      Object.entries(inter.origEdgePoints || {}).forEach(([id, origEdge]) => {
        const edge = findCell(id);
        if (!edge) return;
        if (origEdge.sourcePoint) {
          edge.sourcePoint = { x: origEdge.sourcePoint.x + stepDx, y: origEdge.sourcePoint.y + stepDy };
        }
        if (origEdge.targetPoint) {
          edge.targetPoint = { x: origEdge.targetPoint.x + stepDx, y: origEdge.targetPoint.y + stepDy };
        }
        if (origEdge.waypoints && origEdge.waypoints.length > 0) {
          edge.waypoints = origEdge.waypoints.map((wp) => ({ x: wp.x + stepDx, y: wp.y + stepDy }));
        }
      });
      renderAll();
      renderSmartGuides(state.selectedIds);
      return;
    }

    if (inter.mode === 'resize') {
      const c = findCell(inter.cellId);
      if (!c) return;
      const dx = worldPt.x - inter.startPt.x;
      const dy = worldPt.y - inter.startPt.y;
      const o = inter.orig;
      const h = inter.handle;
      let nx = o.x, ny = o.y, nw = o.width, nh = o.height;
      if (h.includes('e')) nw = Math.max(32, snapValue(o.width + dx));
      if (h.includes('s')) nh = Math.max(24, snapValue(o.height + dy));
      if (h.includes('w')) {
        const rx = Math.min(o.x + o.width - 32, snapValue(o.x + dx));
        nw = o.x + o.width - rx;
        nx = rx;
      }
      if (h.includes('n')) {
        const ry = Math.min(o.y + o.height - 24, snapValue(o.y + dy));
        nh = o.y + o.height - ry;
        ny = ry;
      }
      c.x = nx;
      c.y = ny;
      c.width = nw;
      c.height = nh;
      inter.resized = true;
      renderAll();
      return;
    }

    if (inter.mode === 'connect') {
      inter.currentPt = worldPt;
      renderOverlayHandles();
      const srcCell = inter.sourceId ? findCell(inter.sourceId) : null;
      const p1 = srcCell ? anchorOnVertex(srcCell, worldPt) : inter.startPt;
      overlayLayer.appendChild(el('line', {
        x1: p1.x, y1: p1.y, x2: worldPt.x, y2: worldPt.y,
        stroke: '#0ea5e9', 'stroke-width': 2, 'stroke-dasharray': '5 3',
        'marker-end': 'url(#wb-arrow-classic-end)'
      }));
      return;
    }

    if (inter.mode === 'dragEdgeWp') {
      const edge = findCell(inter.cellId);
      if (!edge || !edge.waypoints || !edge.waypoints[inter.wpIndex]) return;
      const off = inter.parentOff || { x: 0, y: 0 };
      edge.waypoints[inter.wpIndex] = {
        x: snapValue(worldPt.x - off.x),
        y: snapValue(worldPt.y - off.y)
      };
      inter.moved = true;
      renderAll();
      return;
    }

    if (inter.mode === 'dragEdgeSeg') {
      const edge = findCell(inter.cellId);
      if (!edge) return;
      const dx = worldPt.x - inter.startPt.x;
      const dy = worldPt.y - inter.startPt.y;
      if (Math.abs(dx) > 2 || Math.abs(dy) > 2) inter.moved = true;

      if (inter.isOrthogonal) {
        const nextPts = inter.origPts.map((p) => ({ x: p.x, y: p.y }));
        const idxA = inter.segAIndex;
        const idxB = inter.segBIndex;
        if (inter.segHorizontal) {
          const targetY = snapValue(inter.origAxisVal + dy);
          nextPts[idxA].y = targetY;
          nextPts[idxB].y = targetY;
        } else {
          const targetX = snapValue(inter.origAxisVal + dx);
          nextPts[idxA].x = targetX;
          nextPts[idxB].x = targetX;
        }
        const off = inter.parentOff || { x: 0, y: 0 };
        edge.waypoints = nextPts.slice(1, -1).map((p) => ({ x: p.x - off.x, y: p.y - off.y }));
      } else {
        const off = inter.parentOff || { x: 0, y: 0 };
        const wps = inter.baseWaypoints.map((p) => ({ x: p.x, y: p.y }));
        wps[inter.wpIndex] = {
          x: snapValue(inter.origWp.x + dx - off.x),
          y: snapValue(inter.origWp.y + dy - off.y)
        };
        edge.waypoints = wps;
      }
      renderAll();
      return;
    }

    if (inter.mode === 'dragEdgeEnd') {
      const edge = findCell(inter.cellId);
      if (!edge) return;
      const off = getAbsoluteOffset(edge);
      const excludeId = inter.endType === 'source' ? edge.target : edge.source;
      const hoverV = vertexAtPoint(worldPt);
      const validHover = hoverV && hoverV.id !== excludeId ? hoverV : null;
      if (validHover) {
        const port = nearestPortOnVertex(validHover, worldPt);
        inter.snapPort = port;
        if (inter.endType === 'source') {
          edge.source = validHover.id;
          setStyleProp(edge, 'exitX', port.relX);
          setStyleProp(edge, 'exitY', port.relY);
        } else {
          edge.target = validHover.id;
          setStyleProp(edge, 'entryX', port.relX);
          setStyleProp(edge, 'entryY', port.relY);
        }
      } else {
        inter.snapPort = null;
        if (inter.endType === 'source') {
          edge.source = null;
          setStyleProp(edge, 'exitX', null);
          setStyleProp(edge, 'exitY', null);
          edge.sourcePoint = { x: snapValue(worldPt.x - off.x), y: snapValue(worldPt.y - off.y) };
        } else {
          edge.target = null;
          setStyleProp(edge, 'entryX', null);
          setStyleProp(edge, 'entryY', null);
          edge.targetPoint = { x: snapValue(worldPt.x - off.x), y: snapValue(worldPt.y - off.y) };
        }
      }
      inter.moved = true;
      renderAll();
      return;
    }

    if (inter.mode === 'marquee') {
      inter.currentPt = worldPt;
      renderOverlayHandles();
      const x = Math.min(inter.startPt.x, worldPt.x);
      const y = Math.min(inter.startPt.y, worldPt.y);
      const w = Math.abs(worldPt.x - inter.startPt.x);
      const h = Math.abs(worldPt.y - inter.startPt.y);
      overlayLayer.appendChild(el('rect', {
        x, y, width: w, height: h,
        fill: 'rgba(14, 165, 233, 0.12)',
        stroke: '#0ea5e9',
        'stroke-width': 1.2
      }));
    }
  });

  svgEl.addEventListener('pointerup', (ev) => {
    guidesLayer.innerHTML = '';
    if (!state.interaction) return;
    const inter = state.interaction;
    state.interaction = null;
    try { svgEl.releasePointerCapture(ev.pointerId); } catch (_) {}

    if (inter.mode === 'pan') {
      svgEl.style.cursor = state.tool === 'pan' ? 'grab' : 'default';
      return;
    }

    const worldPt = clientToWorld(ev.clientX, ev.clientY);

    if (inter.mode === 'pen') {
      overlayLayer.innerHTML = '';
      if (inter.points.length >= 2) {
        let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
        inter.points.forEach((p) => {
          minX = Math.min(minX, p.x);
          minY = Math.min(minY, p.y);
          maxX = Math.max(maxX, p.x);
          maxY = Math.max(maxY, p.y);
        });
        const w = Math.max(12, maxX - minX);
        const h = Math.max(12, maxY - minY);
        const normPts = inter.points.map((p) => `${((p.x - minX) / w).toFixed(3)},${((p.y - minY) / h).toFixed(3)}`).join('|');
        const strokeColor = state.backdrop === 'dark' ? '#38bdf8' : '#0284c7';
        const cell = {
          id: makeCellId('draw'),
          kind: 'vertex',
          parent: '1',
          value: '',
          style: `shape=topographFreehand;fillColor=none;strokeColor=${strokeColor};strokeWidth=3;topographPoints=${normPts};`,
          x: Math.round(minX),
          y: Math.round(minY),
          width: Math.round(w),
          height: Math.round(h)
        };
        state.cells.push(cell);
        state.selectedIds = new Set([cell.id]);
        pushHistory();
        renderAll();
        updateStyleBar();
        emitSelectionChanged();
        scheduleEmitXML();
      }
      return;
    }

    if (inter.mode === 'connect') {
      const targetVertex = vertexAtPoint(worldPt);
      const dist = Math.hypot(worldPt.x - inter.startPt.x, worldPt.y - inter.startPt.y);
      if (dist > 14) {
        const isDark = state.backdrop === 'dark';
        const edge = {
          id: makeCellId('edge'),
          kind: 'edge',
          parent: '1',
          value: '',
          style: `edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=${isDark ? '#cbd5e1' : '#475569'};strokeWidth=1.5;endArrow=classic;fontSize=11;`,
          source: inter.sourceId,
          target: targetVertex && targetVertex.id !== inter.sourceId ? targetVertex.id : null,
          sourcePoint: { x: Math.round(inter.startPt.x), y: Math.round(inter.startPt.y) },
          targetPoint: { x: Math.round(worldPt.x), y: Math.round(worldPt.y) },
          waypoints: []
        };
        state.cells.push(edge);
        state.selectedIds = new Set([edge.id]);
        setTool('select');
        pushHistory();
        renderAll();
        updateStyleBar();
        emitSelectionChanged();
        scheduleEmitXML();
      } else {
        renderOverlayHandles();
      }
      return;
    }

    if (inter.mode === 'marquee') {
      const x1 = Math.min(inter.startPt.x, worldPt.x);
      const y1 = Math.min(inter.startPt.y, worldPt.y);
      const x2 = Math.max(inter.startPt.x, worldPt.x);
      const y2 = Math.max(inter.startPt.y, worldPt.y);
      if (x2 - x1 > 4 || y2 - y1 > 4) {
        for (const c of state.cells) {
          if (c.kind === 'vertex' && !isEdgeLabelVertex(c)) {
            const r = getAbsoluteRect(c);
            const st = parseStyle(c.style);
            const isContainer = st.swimlane === '1' || st.container === '1' || st.group === '1';
            const intersects = r.x < x2 && r.x + r.width > x1 && r.y < y2 && r.y + r.height > y1;
            if (!intersects) continue;
            if (isContainer) {
              // Select containers if marquee surrounds them or touches their border/header, not purely inside body
              const enclosed = x1 <= r.x && x2 >= r.x + r.width && y1 <= r.y && y2 >= r.y + r.height;
              const strictlyInsideBody = x1 > r.x + 8 && x2 < r.x + r.width - 8 && y1 > r.y + 30 && y2 < r.y + r.height - 8;
              if (enclosed || !strictlyInsideBody) {
                state.selectedIds.add(c.id);
              }
            } else {
              state.selectedIds.add(c.id);
            }
          }
        }
      }
      renderOverlayHandles();
      updateStyleBar();
      emitSelectionChanged();
      return;
    }

    if (inter.mode === 'move' && !inter.moved && inter.pendingNarrowToId) {
      state.selectedIds = new Set([inter.pendingNarrowToId]);
      renderOverlayHandles();
      updateStyleBar();
      emitSelectionChanged();
      return;
    }

    if (inter.moved || inter.resized) {
      if (inter.mode === 'dragEdgeSeg' && inter.isOrthogonal) {
        const edge = findCell(inter.cellId);
        if (edge) {
          const cleanPts = computeEdgePath(edge).pts;
          const off = getAbsoluteOffset(edge);
          if (cleanPts && cleanPts.length >= 2) {
            edge.waypoints = cleanPts.slice(1, -1).map((p) => ({
              x: Math.round(p.x - off.x),
              y: Math.round(p.y - off.y)
            }));
          }
        }
      }
      if (inter.mode === 'dragEdgeEnd' || inter.mode === 'dragEdgeSeg') {
        renderAll();
      }
      pushHistory();
      emitSelectionChanged();
      scheduleEmitXML();
    } else if (inter.mode === 'dragEdgeEnd') {
      renderOverlayHandles();
    }
  });

  // Fallback dblclick handler (when double-clicking empty canvas, or if OS dblclick fires)
  svgEl.addEventListener('dblclick', (ev) => {
    if (state.editingCellId) return;
    const domCellEl = ev.target.closest('[data-cell-id]');
    const worldPt = clientToWorld(ev.clientX, ev.clientY);
    const cell = domCellEl ? findCell(domCellEl.getAttribute('data-cell-id')) : cellAtPoint(worldPt);
    if (cell) {
      state.selectedIds = new Set([cell.id]);
      renderOverlayHandles();
      updateStyleBar();
      emitSelectionChanged();
      startInlineEdit(cell);
      return;
    }
    const defaultNode = STENCILS[0].items[1];
    const created = addItemFromStencil(defaultNode, worldPt.x - defaultNode.width / 2, worldPt.y - defaultNode.height / 2);
    startInlineEdit(created);
  });

  svgEl.addEventListener('wheel', (ev) => {
    ev.preventDefault();
    if (ev.metaKey || ev.ctrlKey) {
      const rect = svgEl.getBoundingClientRect();
      const px = ev.clientX - rect.left;
      const py = ev.clientY - rect.top;
      const factor = ev.deltaY < 0 ? 1.1 : 0.91;
      const nextScale = Math.max(0.25, Math.min(4.0, state.scale * factor));
      state.panX = px - ((px - state.panX) / state.scale) * nextScale;
      state.panY = py - ((py - state.panY) / state.scale) * nextScale;
      state.scale = nextScale;
      applyViewportTransform();
      postMessage('zoomChanged', { zoomPercent: Math.round(state.scale * 100) });
    } else {
      state.panX -= ev.deltaX;
      state.panY -= ev.deltaY;
      applyViewportTransform();
    }
  }, { passive: false });

  // Keyboard Shortcuts (supports draw.io Enter / F2 / direct typing when selected)
  window.addEventListener('keydown', (ev) => {
    if (document.activeElement === inlineEditor || document.activeElement === paletteSearchEl) return;
    if (ev.code === 'Space') {
      state.spaceHeld = true;
      svgEl.style.cursor = 'grab';
    }
    const mod = ev.metaKey || ev.ctrlKey;
    if (mod && ev.key.toLowerCase() === 'a') {
      ev.preventDefault();
      state.selectedIds = new Set(state.cells.filter((c) => !isEdgeLabelVertex(c)).map((c) => c.id));
      renderOverlayHandles();
      updateStyleBar();
      emitSelectionChanged();
      return;
    }
    if (mod && ev.key.toLowerCase() === 'z') {
      ev.preventDefault();
      if (ev.shiftKey) redo(); else undo();
      return;
    }
    if (mod && ev.key.toLowerCase() === 'd') {
      ev.preventDefault();
      duplicateSelection();
      return;
    }
    if (mod && ev.key.toLowerCase() === 'c') {
      state.clipboard = [...state.selectedIds].map(findCell).filter((c) => c && c.kind === 'vertex' && !isEdgeLabelVertex(c));
      return;
    }
    if (mod && ev.key.toLowerCase() === 'v' && state.clipboard.length > 0) {
      ev.preventDefault();
      const newIds = new Set();
      state.clipboard.forEach((v) => {
        const copy = JSON.parse(JSON.stringify(v));
        copy.id = makeCellId('item');
        copy.parent = '1';
        const abs = getAbsoluteRect(v);
        copy.x = abs.x + 28;
        copy.y = abs.y + 28;
        state.cells.push(copy);
        newIds.add(copy.id);
      });
      state.selectedIds = newIds;
      pushHistory();
      renderAll();
      updateStyleBar();
      emitSelectionChanged();
      scheduleEmitXML();
      return;
    }
    if (ev.key === 'Delete' || ev.key === 'Backspace') {
      ev.preventDefault();
      deleteSelection();
      return;
    }
    if ((ev.key === 'Enter' || ev.key === 'F2') && state.selectedIds.size === 1) {
      const cell = findCell([...state.selectedIds][0]);
      if (cell) {
        ev.preventDefault();
        startInlineEdit(cell);
        return;
      }
    }
    if (['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(ev.key) && state.selectedIds.size > 0) {
      ev.preventDefault();
      const step = ev.shiftKey ? 20 : 4;
      const dx = ev.key === 'ArrowLeft' ? -step : (ev.key === 'ArrowRight' ? step : 0);
      const dy = ev.key === 'ArrowUp' ? -step : (ev.key === 'ArrowDown' ? step : 0);
      for (const sid of state.selectedIds) {
        const c = findCell(sid);
        if (c && c.kind === 'vertex' && !isEdgeLabelVertex(c) && !isDescendantOf(c, state.selectedIds)) {
          c.x += dx;
          c.y += dy;
        }
      }
      pushHistory();
      renderAll();
      emitSelectionChanged();
      scheduleEmitXML();
      return;
    }
    if (mod || ev.altKey) return;
    switch (ev.key.toLowerCase()) {
      case 'v': setTool('select'); break;
      case 'h': setTool('pan'); break;
      case 'c': setTool('connect'); break;
      case 'p': setTool('pen'); break;
      case 't': setTool('text'); break;
      case 's': setTool('sticky'); break;
      case 'l': setTool('laser'); break;
      case '[':
        paletteEl.classList.toggle('wb-collapsed');
        paletteExpandBtn.classList.toggle('wb-hidden', !paletteEl.classList.contains('wb-collapsed'));
        break;
      default:
        // Typing a character directly when 1 cell is selected enters inline editing (draw.io standard)
        if (ev.key.length === 1 && state.selectedIds.size === 1) {
          const cell = findCell([...state.selectedIds][0]);
          if (cell) {
            ev.preventDefault();
            startInlineEdit(cell, ev.key);
          }
        }
        break;
    }
  });

  window.addEventListener('keyup', (ev) => {
    if (ev.code === 'Space') {
      state.spaceHeld = false;
      svgEl.style.cursor = state.tool === 'pan' ? 'grab' : 'default';
    }
  });

  // Align & Distribute Actions
  function alignSelection(mode) {
    const verts = [...state.selectedIds].map(findCell).filter((c) => c && c.kind === 'vertex' && !isEdgeLabelVertex(c));
    if (verts.length < 2) return;
    const rects = verts.map((v) => ({ v, r: getAbsoluteRect(v), off: getAbsoluteOffset(v) }));
    const minX = Math.min(...rects.map((x) => x.r.x));
    const maxX = Math.max(...rects.map((x) => x.r.x + x.r.width));
    const minY = Math.min(...rects.map((x) => x.r.y));
    const maxY = Math.max(...rects.map((x) => x.r.y + x.r.height));
    const midX = (minX + maxX) / 2;
    const midY = (minY + maxY) / 2;

    rects.forEach(({ v, r, off }) => {
      if (mode === 'alignLeft') v.x = minX - off.x;
      else if (mode === 'alignRight') v.x = maxX - r.width - off.x;
      else if (mode === 'alignCenter') v.x = midX - r.width / 2 - off.x;
      else if (mode === 'alignTop') v.y = minY - off.y;
      else if (mode === 'alignBottom') v.y = maxY - r.height - off.y;
      else if (mode === 'alignMiddle') v.y = midY - r.height / 2 - off.y;
    });
    pushHistory();
    renderAll();
    emitSelectionChanged();
    scheduleEmitXML();
  }

  function distributeSelection(axis) {
    const verts = [...state.selectedIds].map(findCell).filter((c) => c && c.kind === 'vertex' && !isEdgeLabelVertex(c));
    if (verts.length < 3) return;
    const items = verts.map((v) => ({ v, r: getAbsoluteRect(v), off: getAbsoluteOffset(v) }));
    if (axis === 'h') {
      items.sort((a, b) => a.r.x - b.r.x);
      const start = items[0].r.x;
      const end = items[items.length - 1].r.x + items[items.length - 1].r.width;
      const totalW = items.reduce((s, it) => s + it.r.width, 0);
      const gap = (end - start - totalW) / (items.length - 1);
      let cur = start;
      items.forEach((it) => {
        it.v.x = cur - it.off.x;
        cur += it.r.width + gap;
      });
    } else {
      items.sort((a, b) => a.r.y - b.r.y);
      const start = items[0].r.y;
      const end = items[items.length - 1].r.y + items[items.length - 1].r.height;
      const totalH = items.reduce((s, it) => s + it.r.height, 0);
      const gap = (end - start - totalH) / (items.length - 1);
      let cur = start;
      items.forEach((it) => {
        it.v.y = cur - it.off.y;
        cur += it.r.height + gap;
      });
    }
    pushHistory();
    renderAll();
    emitSelectionChanged();
    scheduleEmitXML();
  }

  function applyThemePreset(presetKey) {
    const p = THEME_PRESETS[presetKey];
    if (!p) return;
    const targets = state.selectedIds.size > 0
      ? [...state.selectedIds].map(findCell).filter(Boolean)
      : state.cells.filter((c) => !isEdgeLabelVertex(c));
    if (targets.length === 0) return;
    targets.forEach((c) => {
      if (c.kind === 'vertex') {
        const st = parseStyle(c.style);
        if (st.text !== '1' && st.group !== '1') {
          setStyleProp(c, 'fillColor', p.fillColor);
          setStyleProp(c, 'gradientColor', p.gradientColor);
          setStyleProp(c, 'strokeColor', p.strokeColor);
          setStyleProp(c, 'strokeWidth', p.strokeWidth);
          setStyleProp(c, 'shadow', p.shadow === '1' ? '1' : null);
        }
        setStyleProp(c, 'fontColor', p.fontColor);
      } else {
        setStyleProp(c, 'strokeColor', p.edgeStroke);
        setStyleProp(c, 'strokeWidth', p.strokeWidth);
      }
    });
    pushHistory();
    renderAll();
    updateStyleBar();
    emitSelectionChanged();
    scheduleEmitXML();
  }

  // Host Bridge Functions
  window.applyWhiteboardStylePatch = function (patch) {
    if (!patch || typeof patch !== 'object') return;
    applyToSelected((c) => {
      if (c.kind === 'vertex') {
        if (patch.fillColor !== undefined) setStyleProp(c, 'fillColor', patch.fillColor);
        if (patch.gradientColor !== undefined) setStyleProp(c, 'gradientColor', patch.gradientColor || null);
        if (patch.opacity !== undefined) setStyleProp(c, 'opacity', patch.opacity >= 100 ? null : String(patch.opacity));
        if (patch.rounded !== undefined) setStyleProp(c, 'rounded', patch.rounded ? '1' : '0');
        if (patch.arcSize !== undefined) setStyleProp(c, 'arcSize', String(patch.arcSize));
        if (patch.shadow !== undefined) setStyleProp(c, 'shadow', patch.shadow ? '1' : null);
        if (patch.verticalLabelPosition !== undefined) {
          const vp = patch.verticalLabelPosition;
          if (vp === 'top') {
            setStyleProp(c, 'verticalLabelPosition', 'top');
            setStyleProp(c, 'verticalAlign', 'bottom');
          } else if (vp === 'bottom') {
            setStyleProp(c, 'verticalLabelPosition', 'bottom');
            setStyleProp(c, 'verticalAlign', 'top');
          } else {
            setStyleProp(c, 'verticalLabelPosition', null);
            setStyleProp(c, 'verticalAlign', 'middle');
          }
        }
      } else {
        if (patch.edgeRoute !== undefined) {
          if (patch.edgeRoute === 'orthogonal') {
            setStyleProp(c, 'edgeStyle', 'orthogonalEdgeStyle');
            setStyleProp(c, 'curved', null);
          } else if (patch.edgeRoute === 'curved') {
            setStyleProp(c, 'edgeStyle', null);
            setStyleProp(c, 'curved', '1');
          } else {
            setStyleProp(c, 'edgeStyle', null);
            setStyleProp(c, 'curved', null);
          }
        }
        if (patch.edgeRounded !== undefined) setStyleProp(c, 'rounded', patch.edgeRounded ? '1' : '0');
        if (patch.startArrow !== undefined) setStyleProp(c, 'startArrow', patch.startArrow);
        if (patch.endArrow !== undefined) setStyleProp(c, 'endArrow', patch.endArrow);
      }

      if (patch.strokeColor !== undefined) setStyleProp(c, 'strokeColor', patch.strokeColor);
      if (patch.strokeWidth !== undefined) setStyleProp(c, 'strokeWidth', String(patch.strokeWidth));
      if (patch.dashStyle !== undefined) {
        if (patch.dashStyle === 'solid') {
          setStyleProp(c, 'dashed', null);
          setStyleProp(c, 'dashPattern', null);
        } else if (patch.dashStyle === 'dotted') {
          setStyleProp(c, 'dashed', '1');
          setStyleProp(c, 'dashPattern', '1 2');
        } else {
          setStyleProp(c, 'dashed', '1');
          setStyleProp(c, 'dashPattern', null);
        }
      }
      if (patch.fontFamily !== undefined) setStyleProp(c, 'fontFamily', patch.fontFamily === 'System' ? null : patch.fontFamily);
      if (patch.fontSize !== undefined) setStyleProp(c, 'fontSize', String(patch.fontSize));
      if (patch.fontColor !== undefined) setStyleProp(c, 'fontColor', patch.fontColor);
      if (patch.align !== undefined) setStyleProp(c, 'align', patch.align);
      if (patch.verticalAlign !== undefined) setStyleProp(c, 'verticalAlign', patch.verticalAlign);
      if (patch.bold !== undefined || patch.italic !== undefined || patch.underline !== undefined) {
        const st = parseStyle(c.style);
        let bits = parseInt(st.fontStyle || '0', 10) || 0;
        if (patch.bold !== undefined) bits = patch.bold ? (bits | 1) : (bits & ~1);
        if (patch.italic !== undefined) bits = patch.italic ? (bits | 2) : (bits & ~2);
        if (patch.underline !== undefined) bits = patch.underline ? (bits | 4) : (bits & ~4);
        setStyleProp(c, 'fontStyle', bits > 0 ? String(bits) : null);
      }
    });
  };

  window.applyWhiteboardGeometryPatch = function (patch) {
    if (!patch || typeof patch !== 'object') return;
    const verts = [...state.selectedIds].map(findCell).filter((c) => c && c.kind === 'vertex' && !isEdgeLabelVertex(c));
    if (verts.length === 0) return;
    verts.forEach((v) => {
      const off = getAbsoluteOffset(v);
      if (patch.x !== undefined && Number.isFinite(Number(patch.x))) v.x = Number(patch.x) - off.x;
      if (patch.y !== undefined && Number.isFinite(Number(patch.y))) v.y = Number(patch.y) - off.y;
      if (patch.width !== undefined && Number.isFinite(Number(patch.width))) v.width = Math.max(20, Number(patch.width));
      if (patch.height !== undefined && Number.isFinite(Number(patch.height))) v.height = Math.max(16, Number(patch.height));
      if (patch.rotation !== undefined && Number.isFinite(Number(patch.rotation))) {
        const rot = ((Number(patch.rotation) % 360) + 360) % 360;
        setStyleProp(v, 'rotation', rot === 0 ? null : String(Math.round(rot)));
      }
    });
    pushHistory();
    renderAll();
    emitSelectionChanged();
    scheduleEmitXML();
  };

  window.runWhiteboardAction = function (action, value) {
    switch (action) {
      case 'bringToFront': reorderSelection(true, true); break;
      case 'bringForward': reorderSelection(true, false); break;
      case 'sendBackward': reorderSelection(false, false); break;
      case 'sendToBack': reorderSelection(false, true); break;
      case 'alignLeft':
      case 'alignCenter':
      case 'alignRight':
      case 'alignTop':
      case 'alignMiddle':
      case 'alignBottom':
        alignSelection(action);
        break;
      case 'distributeH': distributeSelection('h'); break;
      case 'distributeV': distributeSelection('v'); break;
      case 'duplicate': duplicateSelection(); break;
      case 'delete': deleteSelection(); break;
      case 'editText': {
        const cell = [...state.selectedIds].map(findCell).find((c) => c && !isEdgeLabelVertex(c));
        if (cell) startInlineEdit(cell);
        break;
      }
      case 'reverseEdge':
        applyToSelected((c) => {
          if (c.kind !== 'edge') return;
          const prevSrc = c.source;
          c.source = c.target;
          c.target = prevSrc;
          const prevSp = c.sourcePoint;
          c.sourcePoint = c.targetPoint;
          c.targetPoint = prevSp;
          if (c.waypoints && c.waypoints.length > 1) c.waypoints.reverse();
        });
        break;
      case 'resetEdgeRoute':
        applyToSelected((c) => {
          if (c.kind !== 'edge') return;
          c.waypoints = [];
          setStyleProp(c, 'exitX', null);
          setStyleProp(c, 'exitY', null);
          setStyleProp(c, 'entryX', null);
          setStyleProp(c, 'entryY', null);
        });
        break;
      case 'applyThemePreset':
        applyThemePreset(value);
        break;
      case 'fitToView':
        window.zoomToFit();
        break;
      case 'selectAll':
        state.selectedIds = new Set(state.cells.filter((c) => !isEdgeLabelVertex(c)).map((c) => c.id));
        renderOverlayHandles();
        updateStyleBar();
        emitSelectionChanged();
        break;
      case 'setCanvasOption':
        if (value && typeof value === 'object') {
          if (value.gridEnabled !== undefined) {
            state.gridEnabled = Boolean(value.gridEnabled);
            document.body.classList.toggle('wb-grid-hidden', !state.gridEnabled);
            document.body.classList.toggle('wb-grid-visible', state.gridEnabled);
          }
          if (value.gridSize !== undefined && Number(value.gridSize) >= 5) {
            state.gridSize = Number(value.gridSize);
            document.documentElement.style.setProperty('--wb-grid-size', `${state.gridSize}px`);
          }
          if (value.snapToGrid !== undefined) {
            state.snapToGrid = Boolean(value.snapToGrid);
            snapBtn.classList.toggle('active', state.snapToGrid);
          }
          if (value.guidesEnabled !== undefined) {
            state.guidesEnabled = Boolean(value.guidesEnabled);
          }
          if (value.pageView !== undefined) {
            state.pageView = Boolean(value.pageView);
            renderAll();
          }
          emitSelectionChanged();
          scheduleEmitXML();
        }
        break;
      default: break;
    }
  };

  window.importWhiteboardXML = async function (xml, docId, revision) {
    const start = performance.now();
    try {
      const cells = await parseMxFileXML(xml || '');
      const switchedDoc = state.docIdentity !== (docId || '');
      state.docIdentity = docId || '';
      state.importRevision = revision || 0;
      state.suppressEmit = true;
      state.cells = cells;
      state.selectedIds = new Set([...state.selectedIds].filter((id) => findCell(id)));
      if (switchedDoc) {
        state.history = [cloneCells(cells)];
        state.historyIndex = 0;
      } else {
        pushHistory();
      }
      renderAll();
      updateStyleBar();
      emitSelectionChanged();
      if (switchedDoc && cells.length > 0) {
        window.zoomToFit();
      }
      state.suppressEmit = false;

      const bbox = computeContentBounds();
      postMessage('whiteboardRendered', {
        width: Math.round(bbox.width),
        height: Math.round(bbox.height),
        durationMs: Math.max(1, Math.round(performance.now() - start)),
        zoomPercent: Math.round(state.scale * 100),
        elementCount: visibleContentCount()
      });
    } catch (err) {
      state.suppressEmit = false;
      postMessage('whiteboardImportError', {
        line: 1,
        message: err && err.message ? err.message : 'Failed parsing whiteboard XML'
      });
    }
  };

  window.setZoomPercent = function (pct) {
    const targetScale = Math.max(0.25, Math.min(4.0, (Number(pct) || 100) / 100));
    const rect = svgEl.getBoundingClientRect();
    const cx = rect.width / 2;
    const cy = rect.height / 2;
    state.panX = cx - ((cx - state.panX) / state.scale) * targetScale;
    state.panY = cy - ((cy - state.panY) / state.scale) * targetScale;
    state.scale = targetScale;
    applyViewportTransform();
  };

  window.zoomToFit = function () {
    const rect = svgEl.getBoundingClientRect();
    const bbox = computeContentBounds();
    if (rect.width <= 10 || rect.height <= 10) return;
    const pad = 56;
    const availW = Math.max(80, rect.width - pad * 2);
    const availH = Math.max(80, rect.height - pad * 2);
    const nextScale = Math.max(0.25, Math.min(1.6, Math.min(availW / bbox.width, availH / bbox.height)));
    state.scale = nextScale;
    state.panX = (rect.width - bbox.width * nextScale) / 2 - bbox.minX * nextScale;
    state.panY = (rect.height - bbox.height * nextScale) / 2 - bbox.minY * nextScale;
    applyViewportTransform();
    postMessage('zoomChanged', { zoomPercent: Math.round(state.scale * 100) });
  };

  window.setBackdrop = function (mode) {
    const normalized = (mode || 'grid').toLowerCase();
    state.backdrop = normalized;
    document.body.className = 'backdrop-' + normalized + (state.gridEnabled ? ' wb-grid-visible' : ' wb-grid-hidden');
    renderAll();
  };

  window.setSnapToGrid = function (enabled) {
    state.snapToGrid = !!enabled;
    snapBtn.classList.toggle('active', state.snapToGrid);
    emitSelectionChanged();
  };

  window.exportWhiteboardSVG = async function () {
    const bbox = computeContentBounds();
    const pad = 24;
    const vx = Math.floor(bbox.minX - pad);
    const vy = Math.floor(bbox.minY - pad);
    const vw = Math.ceil(bbox.width + pad * 2);
    const vh = Math.ceil(bbox.height + pad * 2);

    const svgClone = document.createElementNS(SVG_NS, 'svg');
    svgClone.setAttribute('xmlns', SVG_NS);
    svgClone.setAttribute('width', String(vw));
    svgClone.setAttribute('height', String(vh));
    svgClone.setAttribute('viewBox', `${vx} ${vy} ${vw} ${vh}`);

    const defsClone = defsEl.cloneNode(true);
    const itemsClone = itemsLayer.cloneNode(true);
    svgClone.appendChild(defsClone);
    svgClone.appendChild(itemsClone);

    const serializer = new XMLSerializer();
    const svg = '<?xml version="1.0" encoding="UTF-8"?>\n' + serializer.serializeToString(svgClone);
    return JSON.stringify({ svg, width: vw, height: vh });
  };

  window.rasterizeWhiteboardPNG = async function (targetWidth, targetHeight, backgroundHex) {
    const info = JSON.parse(await window.exportWhiteboardSVG());
    const w = Math.max(1, targetWidth || info.width);
    const h = Math.max(1, targetHeight || info.height);
    const svgURI = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(info.svg);

    return await new Promise((resolve, reject) => {
      const img = new Image();
      img.onload = function () {
        const canvas = document.createElement('canvas');
        canvas.width = w;
        canvas.height = h;
        const ctx = canvas.getContext('2d');
        if (backgroundHex) {
          ctx.fillStyle = backgroundHex;
          ctx.fillRect(0, 0, w, h);
        }
        ctx.drawImage(img, 0, 0, w, h);
        const dataUrl = canvas.toDataURL('image/png');
        resolve(dataUrl.split(',')[1] || '');
      };
      img.onerror = function () {
        reject(new Error('Failed rasterizing whiteboard SVG.'));
      };
      img.src = svgURI;
    });
  };

  window.whiteboardInspectState = function () {
    const bbox = computeContentBounds();
    const hasSquishedText = Boolean(document.querySelector('#wb-layer-items tspan[textLength], #wb-layer-items text[textLength]'));
    return JSON.stringify({
      hasSVG: !!document.querySelector('#wb-layer-items > g'),
      elementCount: visibleContentCount(),
      tool: state.tool,
      snapToGrid: state.snapToGrid,
      hasSquishedText,
      isEditingInline: !inlineEditor.classList.contains('wb-hidden'),
      editingCellId: state.editingCellId,
      width: Math.round(bbox.width),
      height: Math.round(bbox.height)
    });
  };

  window.whiteboardAddItemForTest = function (stencilId) {
    for (const sec of STENCILS) {
      const item = sec.items.find((it) => it.id === stencilId);
      if (item) {
        const created = addItemFromStencil(item, 140, 140);
        return created.id;
      }
    }
    return null;
  };

  window.whiteboardTestDoubleClickEdit = function (cellId, nextText) {
    const target = cellId ? findCell(cellId) : state.cells.find((c) => !isEdgeLabelVertex(c));
    if (!target) return false;
    state.selectedIds = new Set([target.id]);
    startInlineEdit(target);
    const editorOpened = !inlineEditor.classList.contains('wb-hidden') && state.editingCellId === target.id;
    if (!editorOpened) return false;
    if (nextText !== undefined) {
      inlineEditor.value = String(nextText);
      commitInlineEdit();
    }
    return true;
  };

  window.whiteboardTestMultiDrag = function (cellIds, dxWorld, dyWorld) {
    const targets = (cellIds || []).map(findCell).filter((c) => c && c.kind === 'vertex');
    if (targets.length < 2) return null;
    state.selectedIds = new Set(targets.map((t) => t.id));
    renderOverlayHandles();

    const before = targets.map((t) => ({ id: t.id, x: t.x, y: t.y }));
    const anchor = targets[0];
    const startRect = svgEl.getBoundingClientRect();
    const abs = getAbsoluteRect(anchor);
    const startClientX = startRect.left + state.panX + (abs.x + abs.width / 2) * state.scale;
    const startClientY = startRect.top + state.panY + (abs.y + abs.height / 2) * state.scale;
    const endClientX = startClientX + dxWorld * state.scale;
    const endClientY = startClientY + dyWorld * state.scale;

    const anchorEl = itemsLayer.querySelector(`[data-cell-id="${anchor.id}"]`) || svgEl;
    anchorEl.dispatchEvent(new PointerEvent('pointerdown', {
      bubbles: true, button: 0, clientX: startClientX, clientY: startClientY, detail: 1, pointerId: 1
    }));
    svgEl.dispatchEvent(new PointerEvent('pointermove', {
      bubbles: true, button: 0, clientX: endClientX, clientY: endClientY, pointerId: 1
    }));
    svgEl.dispatchEvent(new PointerEvent('pointerup', {
      bubbles: true, button: 0, clientX: endClientX, clientY: endClientY, pointerId: 1
    }));

    return {
      selectionCount: state.selectedIds.size,
      deltas: before.map((b) => {
        const after = findCell(b.id);
        return { id: b.id, dx: after.x - b.x, dy: after.y - b.y };
      })
    };
  };

  window.whiteboardTestEdgeSegmentDrag = function (edgeId, dxWorld, dyWorld) {
    const edge = findCell(edgeId);
    if (!edge || edge.kind !== 'edge') return null;
    state.selectedIds = new Set([edge.id]);
    renderOverlayHandles();
    const { pts } = computeEdgePath(edge);
    if (!pts || pts.length < 2) return null;
    const segIdx = Math.floor((pts.length - 2) / 2);
    const segHandle = overlayLayer.querySelector(`[data-edge-seg="${segIdx}"][data-cell-id="${edge.id}"]`) || svgEl;
    const startRect = svgEl.getBoundingClientRect();
    const a = pts[segIdx];
    const b = pts[segIdx + 1];
    const midX = (a.x + b.x) / 2;
    const midY = (a.y + b.y) / 2;
    const startClientX = startRect.left + state.panX + midX * state.scale;
    const startClientY = startRect.top + state.panY + midY * state.scale;
    const endClientX = startClientX + dxWorld * state.scale;
    const endClientY = startClientY + dyWorld * state.scale;

    segHandle.dispatchEvent(new PointerEvent('pointerdown', {
      bubbles: true, button: 0, clientX: startClientX, clientY: startClientY, detail: 1, pointerId: 2
    }));
    svgEl.dispatchEvent(new PointerEvent('pointermove', {
      bubbles: true, button: 0, clientX: endClientX, clientY: endClientY, pointerId: 2
    }));
    svgEl.dispatchEvent(new PointerEvent('pointerup', {
      bubbles: true, button: 0, clientX: endClientX, clientY: endClientY, pointerId: 2
    }));

    return {
      waypointCount: (edge.waypoints || []).length,
      waypoints: edge.waypoints || []
    };
  };

  // Initialize
  buildPalette('');
  applyViewportTransform();
})();
