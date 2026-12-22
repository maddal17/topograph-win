(function () {
  'use strict';

  const SVG_NS = 'http://www.w3.org/2000/svg';

  const STENCILS = [
    {
      section: 'Basic & Flow',
      items: [
        { id: 'rect', label: 'Rectangle', width: 140, height: 68, value: 'Box', style: 'rounded=0;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#334155;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'rounded', label: 'Rounded', width: 150, height: 70, value: 'Step', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#e0f2fe;strokeColor=#0284c7;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'pill', label: 'Start / End', width: 140, height: 52, value: 'Start', style: 'rounded=1;arcSize=50;whiteSpace=wrap;html=1;fillColor=#dcfce7;strokeColor=#16a34a;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'ellipse', label: 'Circle', width: 96, height: 96, value: 'State', style: 'ellipse;whiteSpace=wrap;html=1;fillColor=#ede9fe;strokeColor=#7c3aed;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'diamond', label: 'Decision', width: 120, height: 84, value: 'Valid?', style: 'rhombus;whiteSpace=wrap;html=1;fillColor=#fef3c7;strokeColor=#d97706;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'parallelogram', label: 'Input / Out', width: 150, height: 64, value: 'Payload', style: 'shape=parallelogram;whiteSpace=wrap;html=1;fillColor=#f1f5f9;strokeColor=#475569;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'cylinder', label: 'Database', width: 120, height: 82, value: 'Database', style: 'shape=cylinder3;whiteSpace=wrap;html=1;fillColor=#fef3c7;strokeColor=#d97706;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'document', label: 'Document', width: 136, height: 76, value: 'Spec', style: 'shape=document;whiteSpace=wrap;html=1;fillColor=#f8fafc;strokeColor=#475569;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'cloud', label: 'Cloud', width: 150, height: 86, value: 'Cloud', style: 'ellipse;shape=cloud;whiteSpace=wrap;html=1;fillColor=#e0f2fe;strokeColor=#0284c7;strokeWidth=2;fontSize=13;fontColor=#0f172a;' },
        { id: 'sticky', label: 'Sticky Note', width: 156, height: 112, value: 'Note...', style: 'shape=note;whiteSpace=wrap;html=1;fillColor=#fef08a;strokeColor=#ca8a04;strokeWidth=1.5;fontSize=13;fontColor=#1e293b;' },
        { id: 'text', label: 'Text', width: 140, height: 38, value: 'Label', style: 'text;html=1;fillColor=none;strokeColor=none;fontSize=15;fontColor=#0f172a;' },
        { id: 'container', label: 'Frame', width: 320, height: 220, value: 'Subsystem', style: 'swimlane;rounded=1;fillColor=#f8fafc;strokeColor=#94a3b8;strokeWidth=1.5;dashed=1;fontSize=13;fontColor=#334155;' }
      ]
    },
    {
      section: 'Architecture Items',
      items: [
        { id: 'arch-user', label: 'User', width: 120, height: 76, value: 'User', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#f1f5f9;strokeColor=#475569;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=user;' },
        { id: 'arch-mobile', label: 'Mobile App', width: 148, height: 76, value: 'Mobile App', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#e0f2fe;strokeColor=#0284c7;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=mobile;' },
        { id: 'arch-web', label: 'Web Browser', width: 154, height: 76, value: 'Web Client', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#e0f2fe;strokeColor=#0284c7;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=browser;' },
        { id: 'arch-gateway', label: 'API Gateway', width: 162, height: 76, value: 'API Gateway', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#ede9fe;strokeColor=#7c3aed;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=gateway;' },
        { id: 'arch-service', label: 'Service', width: 156, height: 76, value: 'Microservice', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#dcfce7;strokeColor=#16a34a;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=service;' },
        { id: 'arch-db', label: 'DB Store', width: 152, height: 80, value: 'PostgreSQL', style: 'shape=cylinder3;whiteSpace=wrap;html=1;fillColor=#fef3c7;strokeColor=#d97706;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=database;' },
        { id: 'arch-queue', label: 'Queue / Kafka', width: 158, height: 74, value: 'Event Bus', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#f1f5f9;strokeColor=#475569;strokeWidth=2;dashed=1;fontSize=13;fontColor=#0f172a;topographIcon=queue;' },
        { id: 'arch-cache', label: 'Cache / Redis', width: 148, height: 72, value: 'Redis Cache', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#fee2e2;strokeColor=#dc2626;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=cache;' },
        { id: 'arch-lb', label: 'Load Balancer', width: 156, height: 74, value: 'Load Balancer', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#e0f2fe;strokeColor=#0369a1;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=lb;' },
        { id: 'arch-auth', label: 'Security / Auth', width: 150, height: 74, value: 'Auth Service', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#fce7f3;strokeColor=#db2777;strokeWidth=2;fontSize=13;fontColor=#0f172a;topographIcon=shield;' },
        { id: 'arch-ext', label: 'External API', width: 154, height: 74, value: 'External API', style: 'rounded=1;whiteSpace=wrap;html=1;fillColor=#f8fafc;strokeColor=#64748b;strokeWidth=2;dashed=1;fontSize=13;fontColor=#0f172a;topographIcon=external;' }
      ]
    }
  ];

  const FILL_SWATCHES = ['none', '#ffffff', '#e0f2fe', '#dcfce7', '#fef3c7', '#fef08a', '#fee2e2', '#ede9fe', '#f1f5f9', '#1e293b'];
  const STROKE_SWATCHES = ['none', '#0f172a', '#334155', '#0284c7', '#16a34a', '#d97706', '#dc2626', '#7c3aed', '#64748b'];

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
  const snapBtn = document.getElementById('wb-snap');
  const svgEl = document.getElementById('wb-svg');
  const viewportEl = document.getElementById('wb-viewport');
  const itemsLayer = document.getElementById('wb-layer-items');
  const overlayLayer = document.getElementById('wb-layer-overlay');
  const laserLayer = document.getElementById('wb-layer-laser');
  const inlineEditor = document.getElementById('wb-inline-editor');

  // Application State
  const state = {
    docIdentity: '',
    importRevision: 0,
    backdrop: 'grid',
    snapToGrid: true,
    gridSize: 20,
    tool: 'select',
    panX: 0,
    panY: 0,
    scale: 1,
    nextId: 10,
    cells: [], // { id, kind: 'vertex'|'edge', parent, value, style, x, y, width, height, source, target, sourcePoint, targetPoint, waypoints }
    selectedIds: new Set(),
    hoverCellId: null,
    history: [],
    historyIndex: -1,
    clipboard: [],
    interaction: null,
    editingCellId: null,
    emitTimer: null,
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
      .map(([k, v]) => (v === '1' && ['text', 'ellipse', 'rhombus', 'swimlane'].includes(k) ? k : `${k}=${v}`))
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
    return String(raw)
      .replace(/&#xa;/gi, '\n')
      .replace(/&#10;/g, '\n')
      .replace(/<br\s*\/?>/gi, '\n')
      .replace(/&lt;/g, '<')
      .replace(/&gt;/g, '>')
      .replace(/&amp;/g, '&');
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
    return Math.round(v / state.gridSize) * state.gridSize;
  }

  function cloneCells(cells) {
    return JSON.parse(JSON.stringify(cells));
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

  function findCell(id) {
    return state.cells.find((c) => c.id === id) || null;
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

    const rootEl = modelEl.querySelector('root');
    if (!rootEl) return [];

    const cells = [];
    const cellNodes = Array.from(rootEl.querySelectorAll('mxCell'));
    let maxNum = 10;

    for (const node of cellNodes) {
      const id = node.getAttribute('id') || makeCellId('cell');
      if (id === '0' || id === '1') continue;
      const numericMatch = id.match(/(\d+)$/);
      if (numericMatch) maxNum = Math.max(maxNum, parseInt(numericMatch[1], 10) + 1);

      const isEdge = node.getAttribute('edge') === '1';
      const isVertex = node.getAttribute('vertex') === '1' || !isEdge;
      const style = node.getAttribute('style') || '';
      const value = decodeLabel(node.getAttribute('value') || '');
      const parent = node.getAttribute('parent') || '1';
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
                waypoints.push({ x: parseFloat(wp.getAttribute('x') || '0'), y: parseFloat(wp.getAttribute('y') || '0') });
              });
            }
          });
        }
        cells.push({
          id,
          kind: 'edge',
          parent,
          value,
          style: style || 'edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=#334155;strokeWidth=2;endArrow=classic;',
          source: node.getAttribute('source') || null,
          target: node.getAttribute('target') || null,
          sourcePoint: sourcePoint || { x: 100, y: 100 },
          targetPoint: targetPoint || { x: 240, y: 100 },
          waypoints
        });
      } else if (isVertex) {
        const x = geom ? parseFloat(geom.getAttribute('x') || '100') : 100;
        const y = geom ? parseFloat(geom.getAttribute('y') || '100') : 100;
        const width = geom ? parseFloat(geom.getAttribute('width') || '140') : 140;
        const height = geom ? parseFloat(geom.getAttribute('height') || '68') : 68;
        cells.push({
          id,
          kind: 'vertex',
          parent,
          value,
          style: style || 'rounded=1;whiteSpace=wrap;html=1;fillColor=#ffffff;strokeColor=#334155;strokeWidth=2;',
          x: Number.isFinite(x) ? x : 100,
          y: Number.isFinite(y) ? y : 100,
          width: Math.max(20, Number.isFinite(width) ? width : 140),
          height: Math.max(16, Number.isFinite(height) ? height : 68)
        });
      }
    }

    state.nextId = Math.max(state.nextId, maxNum);
    return cells;
  }

  function serializeMxFileXML() {
    const lines = [
      '<mxfile host="Topograph" version="1.0">',
      '  <diagram id="page-1" name="Page-1">',
      '    <mxGraphModel dx="1200" dy="800" grid="1" gridSize="20" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="1600" pageHeight="1000">',
      '      <root>',
      '        <mxCell id="0" />',
      '        <mxCell id="1" parent="0" />'
    ];

    for (const c of state.cells) {
      const styleAttr = escapeXml(c.style || '');
      const valAttr = escapeXml(c.value || '');
      const parentAttr = escapeXml(c.parent || '1');
      if (c.kind === 'vertex') {
        lines.push(`        <mxCell id="${escapeXml(c.id)}" value="${valAttr}" style="${styleAttr}" vertex="1" parent="${parentAttr}">`);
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
        elementCount: state.cells.length
      });
    }, 150);
  }

  // Geometry & Edge Routing
  function vertexCenter(v) {
    return { x: v.x + v.width / 2, y: v.y + v.height / 2 };
  }

  function anchorOnVertex(v, otherPt) {
    const cx = v.x + v.width / 2;
    const cy = v.y + v.height / 2;
    const dx = otherPt.x - cx;
    const dy = otherPt.y - cy;
    if (Math.abs(dx) < 0.001 && Math.abs(dy) < 0.001) return { x: v.x + v.width, y: cy, side: 'e' };
    if (Math.abs(dx) * v.height > Math.abs(dy) * v.width) {
      return dx >= 0 ? { x: v.x + v.width, y: cy, side: 'e' } : { x: v.x, y: cy, side: 'w' };
    }
    return dy >= 0 ? { x: cx, y: v.y + v.height, side: 's' } : { x: cx, y: v.y, side: 'n' };
  }

  function edgeEndpoints(edge) {
    const srcCell = edge.source ? findCell(edge.source) : null;
    const tgtCell = edge.target ? findCell(edge.target) : null;
    const approxSrc = srcCell ? vertexCenter(srcCell) : (edge.sourcePoint || { x: 100, y: 100 });
    const approxTgt = tgtCell ? vertexCenter(tgtCell) : (edge.targetPoint || { x: 240, y: 100 });
    const p1 = srcCell ? anchorOnVertex(srcCell, approxTgt) : { ...approxSrc, side: 'e' };
    const p2 = tgtCell ? anchorOnVertex(tgtCell, approxSrc) : { ...approxTgt, side: 'w' };
    return { p1, p2 };
  }

  function computeEdgePath(edge) {
    const style = parseStyle(edge.style);
    const { p1, p2 } = edgeEndpoints(edge);
    const mid = { x: (p1.x + p2.x) / 2, y: (p1.y + p2.y) / 2 };

    if (style.curved === '1') {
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
        labelPos
      };
    }

    if (style.edgeStyle === 'orthogonalEdgeStyle') {
      const horizontalFirst = (p1.side === 'e' || p1.side === 'w');
      let pts;
      if (horizontalFirst) {
        const mx = (p1.x + p2.x) / 2;
        pts = [p1, { x: mx, y: p1.y }, { x: mx, y: p2.y }, p2];
      } else {
        const my = (p1.y + p2.y) / 2;
        pts = [p1, { x: p1.x, y: my }, { x: p2.x, y: my }, p2];
      }
      const d = pts.map((pt, idx) => `${idx === 0 ? 'M' : 'L'} ${pt.x} ${pt.y}`).join(' ');
      return { d, p1, p2, labelPos: mid };
    }

    return { d: `M ${p1.x} ${p1.y} L ${p2.x} ${p2.y}`, p1, p2, labelPos: mid };
  }

  function computeContentBounds() {
    let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
    for (const c of state.cells) {
      if (c.kind === 'vertex') {
        minX = Math.min(minX, c.x);
        minY = Math.min(minY, c.y);
        maxX = Math.max(maxX, c.x + c.width);
        maxY = Math.max(maxY, c.y + c.height);
      } else {
        const { p1, p2 } = edgeEndpoints(c);
        minX = Math.min(minX, p1.x, p2.x);
        minY = Math.min(minY, p1.y, p2.y);
        maxX = Math.max(maxX, p1.x, p2.x);
        maxY = Math.max(maxY, p1.y, p2.y);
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

  function createLabelElement(text, cx, cy, fontSize, fontColor, maxWidth) {
    if (!text) return null;
    const rawLines = String(text).split('\n');
    const lineHeight = fontSize * 1.25;
    const textEl = el('text', {
      x: cx,
      y: cy - ((rawLines.length - 1) * lineHeight) / 2,
      'text-anchor': 'middle',
      'dominant-baseline': 'central',
      'font-family': '-apple-system, BlinkMacSystemFont, Segoe UI, sans-serif',
      'font-size': fontSize,
      fill: fontColor,
      'pointer-events': 'none'
    });
    rawLines.forEach((line, i) => {
      const tspan = el('tspan', {
        x: cx,
        dy: i === 0 ? 0 : lineHeight
      }, line || ' ');
      if (maxWidth && line.length * fontSize * 0.55 > maxWidth) {
        tspan.setAttribute('textLength', String(Math.max(24, maxWidth - 10)));
        tspan.setAttribute('lengthAdjust', 'spacingAndGlyphs');
      }
      textEl.appendChild(tspan);
    });
    return textEl;
  }

  function renderVertexShape(cell, style) {
    const g = el('g', { 'data-cell-id': cell.id, style: 'cursor: move;' });
    const isDarkBackdrop = state.backdrop === 'dark';
    let fill = style.fillColor && style.fillColor !== 'default' ? style.fillColor : '#ffffff';
    let stroke = style.strokeColor && style.strokeColor !== 'default' ? style.strokeColor : '#334155';
    let fontColor = style.fontColor && style.fontColor !== 'default' ? style.fontColor : (isDarkBackdrop && (fill === 'none' || style.text === '1') ? '#f1f5f9' : '#0f172a');
    if (isDarkBackdrop && style.text === '1' && (!style.fontColor || style.fontColor === '#0f172a')) {
      fontColor = '#f1f5f9';
    }
    const strokeWidth = parseFloat(style.strokeWidth || '2') || 2;
    const dashed = style.dashed === '1' ? '6 4' : null;
    const fontSize = parseFloat(style.fontSize || '13') || 13;
    const x = cell.x;
    const y = cell.y;
    const w = cell.width;
    const h = cell.height;
    const shape = style.shape || '';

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

    if (style.text === '1') {
      g.appendChild(el('rect', {
        x, y, width: w, height: h,
        fill: fill === 'none' ? 'transparent' : fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
    } else if (shape === 'cylinder3' || shape === 'cylinder') {
      const ry = Math.min(14, h * 0.18);
      const bodyD = `M ${x} ${y + ry} L ${x} ${y + h - ry} A ${w / 2} ${ry} 0 0 0 ${x + w} ${y + h - ry} L ${x + w} ${y + ry} Z`;
      g.appendChild(el('path', {
        d: bodyD,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
      g.appendChild(el('ellipse', {
        cx: x + w / 2,
        cy: y + ry,
        rx: w / 2,
        ry,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth
      }));
    } else if (style.rhombus === '1') {
      const pts = `${x + w / 2},${y} ${x + w},${y + h / 2} ${x + w / 2},${y + h} ${x},${y + h / 2}`;
      g.appendChild(el('polygon', {
        points: pts,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
    } else if (shape === 'cloud') {
      const d = `M ${x + w * 0.25} ${y + h * 0.78} ` +
        `C ${x + w * 0.05} ${y + h * 0.78}, ${x + w * 0.02} ${y + h * 0.45}, ${x + w * 0.2} ${y + h * 0.38} ` +
        `C ${x + w * 0.22} ${y + h * 0.12}, ${x + w * 0.52} ${y + h * 0.06}, ${x + w * 0.64} ${y + h * 0.24} ` +
        `C ${x + w * 0.85} ${y + h * 0.18}, ${x + w * 0.98} ${y + h * 0.45}, ${x + w * 0.86} ${y + h * 0.65} ` +
        `C ${x + w * 0.94} ${y + h * 0.78}, ${x + w * 0.8} ${y + h * 0.85}, ${x + w * 0.68} ${y + h * 0.8} ` +
        `C ${x + w * 0.56} ${y + h * 0.92}, ${x + w * 0.36} ${y + h * 0.88}, ${x + w * 0.25} ${y + h * 0.78} Z`;
      g.appendChild(el('path', {
        d,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
    } else if (style.ellipse === '1') {
      g.appendChild(el('ellipse', {
        cx: x + w / 2,
        cy: y + h / 2,
        rx: w / 2,
        ry: h / 2,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
    } else if (shape === 'parallelogram') {
      const offset = Math.min(24, w * 0.18);
      const pts = `${x + offset},${y} ${x + w},${y} ${x + w - offset},${y + h} ${x},${y + h}`;
      g.appendChild(el('polygon', {
        points: pts,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
    } else if (shape === 'document') {
      const wave = Math.min(16, h * 0.2);
      const d = `M ${x} ${y} L ${x + w} ${y} L ${x + w} ${y + h - wave} Q ${x + w * 0.75} ${y + h - wave * 2}, ${x + w * 0.5} ${y + h - wave} T ${x} ${y + h - wave * 0.4} Z`;
      g.appendChild(el('path', {
        d,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
    } else if (shape === 'note') {
      const fold = 16;
      const d = `M ${x} ${y} L ${x + w - fold} ${y} L ${x + w} ${y + fold} L ${x + w} ${y + h} L ${x} ${y + h} Z`;
      g.appendChild(el('path', {
        d,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
      g.appendChild(el('path', {
        d: `M ${x + w - fold} ${y} L ${x + w - fold} ${y + fold} L ${x + w} ${y + fold}`,
        fill: 'rgba(15, 23, 42, 0.08)',
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': Math.max(1, strokeWidth - 0.5)
      }));
    } else if (style.swimlane === '1') {
      const rx = 8;
      g.appendChild(el('rect', {
        x, y, width: w, height: h, rx, ry: rx,
        fill,
        'fill-opacity': 0.55,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
      g.appendChild(el('line', {
        x1: x, y1: y + 28, x2: x + w, y2: y + 28,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': 1
      }));
      const hdrLabel = createLabelElement(cell.value, x + w / 2, y + 14, fontSize, fontColor, w - 16);
      if (hdrLabel) g.appendChild(hdrLabel);
      return g;
    } else {
      const rx = style.rounded === '1'
        ? (style.arcSize === '50' ? Math.min(w, h) / 2 : 10)
        : 2;
      g.appendChild(el('rect', {
        x, y, width: w, height: h, rx, ry: rx,
        fill,
        stroke: stroke === 'none' ? 'none' : stroke,
        'stroke-width': strokeWidth,
        'stroke-dasharray': dashed
      }));
    }

    const iconKey = style.topographIcon;
    let labelCenterY = y + h / 2;
    let labelX = x + w / 2;
    if (iconKey && ICON_PATHS[iconKey] && w >= 90 && h >= 52) {
      const iconG = el('g', {
        transform: `translate(${x + 12}, ${y + (h - 20) / 2}) scale(0.84)`,
        color: stroke === 'none' ? fontColor : stroke,
        'pointer-events': 'none'
      });
      iconG.innerHTML = ICON_PATHS[iconKey];
      g.appendChild(iconG);
      labelX = x + 26 + (w - 28) / 2;
    } else if (shape === 'cylinder3' || shape === 'cylinder') {
      labelCenterY = y + h * 0.56;
    }

    const labelEl = createLabelElement(cell.value, labelX, labelCenterY, fontSize, fontColor, iconKey ? w - 34 : w - 12);
    if (labelEl) g.appendChild(labelEl);
    return g;
  }

  function renderEdgeShape(cell, style) {
    const g = el('g', { 'data-cell-id': cell.id, style: 'cursor: pointer;' });
    const isDarkBackdrop = state.backdrop === 'dark';
    const stroke = style.strokeColor && style.strokeColor !== 'default'
      ? style.strokeColor
      : (isDarkBackdrop ? '#cbd5e1' : '#334155');
    const strokeWidth = parseFloat(style.strokeWidth || '2') || 2;
    const dashed = style.dashed === '1' ? '6 4' : null;
    const { d, labelPos } = computeEdgePath(cell);

    const endArrow = style.endArrow || 'classic';
    const startArrow = style.startArrow || 'none';

    const hitPath = el('path', {
      d,
      fill: 'none',
      stroke: 'transparent',
      'stroke-width': 14
    });
    const visPath = el('path', {
      d,
      fill: 'none',
      stroke: stroke === 'none' ? '#334155' : stroke,
      'stroke-width': strokeWidth,
      'stroke-dasharray': dashed,
      'stroke-linecap': 'round',
      'stroke-linejoin': 'round'
    });
    if (endArrow !== 'none') visPath.setAttribute('marker-end', 'url(#wb-arrow-end)');
    if (startArrow !== 'none') visPath.setAttribute('marker-start', 'url(#wb-arrow-start)');

    g.appendChild(hitPath);
    g.appendChild(visPath);

    if (cell.value) {
      const fontSize = parseFloat(style.fontSize || '11') || 11;
      const fontColor = style.fontColor || (isDarkBackdrop ? '#e2e8f0' : '#334155');
      const padW = Math.max(34, cell.value.length * fontSize * 0.58 + 10);
      g.appendChild(el('rect', {
        x: labelPos.x - padW / 2,
        y: labelPos.y - (fontSize + 6) / 2,
        width: padW,
        height: fontSize + 6,
        rx: 4,
        fill: isDarkBackdrop ? '#1e293b' : '#ffffff',
        'fill-opacity': 0.92,
        'pointer-events': 'none'
      }));
      const lbl = createLabelElement(cell.value, labelPos.x, labelPos.y, fontSize, fontColor);
      if (lbl) g.appendChild(lbl);
    }
    return g;
  }

  function renderAll() {
    itemsLayer.innerHTML = '';
    overlayLayer.innerHTML = '';

    // Draw containers (swimlanes) behind, then regular vertices, then edges
    const sorted = [...state.cells].sort((a, b) => {
      const aRank = a.kind === 'edge' ? 2 : (parseStyle(a.style).swimlane === '1' ? 0 : 1);
      const bRank = b.kind === 'edge' ? 2 : (parseStyle(b.style).swimlane === '1' ? 0 : 1);
      return aRank - bRank;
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

    // Selection highlights & resize handles
    for (const id of state.selectedIds) {
      const c = findCell(id);
      if (!c) continue;
      if (c.kind === 'vertex') {
        overlayLayer.appendChild(el('rect', {
          x: c.x - 2,
          y: c.y - 2,
          width: c.width + 4,
          height: c.height + 4,
          fill: 'none',
          stroke: '#0ea5e9',
          'stroke-width': 1.5,
          'stroke-dasharray': '4 3',
          'pointer-events': 'none'
        }));

        if (state.selectedIds.size === 1) {
          const handles = [
            { handle: 'nw', x: c.x, y: c.y, cursor: 'nwse-resize' },
            { handle: 'n', x: c.x + c.width / 2, y: c.y, cursor: 'ns-resize' },
            { handle: 'ne', x: c.x + c.width, y: c.y, cursor: 'nesw-resize' },
            { handle: 'e', x: c.x + c.width, y: c.y + c.height / 2, cursor: 'ew-resize' },
            { handle: 'se', x: c.x + c.width, y: c.y + c.height, cursor: 'nwse-resize' },
            { handle: 's', x: c.x + c.width / 2, y: c.y + c.height, cursor: 'ns-resize' },
            { handle: 'sw', x: c.x, y: c.y + c.height, cursor: 'nesw-resize' },
            { handle: 'w', x: c.x, y: c.y + c.height / 2, cursor: 'ew-resize' }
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
        const { p1, p2 } = edgeEndpoints(c);
        overlayLayer.appendChild(el('circle', {
          cx: p1.x, cy: p1.y, r: 5,
          fill: '#ffffff', stroke: '#0284c7', 'stroke-width': 2,
          'data-edge-end': 'source', 'data-cell-id': c.id, style: 'cursor: crosshair;'
        }));
        overlayLayer.appendChild(el('circle', {
          cx: p2.x, cy: p2.y, r: 5,
          fill: '#ffffff', stroke: '#0284c7', 'stroke-width': 2,
          'data-edge-end': 'target', 'data-cell-id': c.id, style: 'cursor: crosshair;'
        }));
      }
    }

    // Connection ports when hovering/connecting or single-selected vertex
    const portTargetId = state.hoverCellId || (state.selectedIds.size === 1 ? [...state.selectedIds][0] : null);
    if (portTargetId && (state.tool === 'select' || state.tool === 'connect')) {
      const v = findCell(portTargetId);
      if (v && v.kind === 'vertex') {
        const ports = [
          { x: v.x + v.width / 2, y: v.y },
          { x: v.x + v.width, y: v.y + v.height / 2 },
          { x: v.x + v.width / 2, y: v.y + v.height },
          { x: v.x, y: v.y + v.height / 2 }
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

  // Contextual Style Bar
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

  function updateStyleBar() {
    const selected = [...state.selectedIds].map(findCell).filter(Boolean);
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
      btn.classList.toggle('active', (firstStyle.strokeColor || '#334155') === btn.dataset.color);
    });
    strokeWidthSel.value = firstStyle.strokeWidth || '2';
    dashedBtn.classList.toggle('active', firstStyle.dashed === '1');
    fontSizeSel.value = firstStyle.fontSize || (selected[0].kind === 'edge' ? '11' : '13');

    if (hasEdge) {
      const firstEdge = selected.find((c) => c.kind === 'edge');
      const es = parseStyle(firstEdge.style);
      edgeRouteSel.value = es.curved === '1' ? 'curved' : (es.edgeStyle === 'orthogonalEdgeStyle' ? 'orthogonal' : 'straight');
      edgeArrowsSel.value = `${es.endArrow || 'classic'}-${es.startArrow || 'none'}`;
    }
  }

  function applyToSelected(mutator) {
    const selected = [...state.selectedIds].map(findCell).filter(Boolean);
    if (selected.length === 0) return;
    selected.forEach(mutator);
    pushHistory();
    renderAll();
    updateStyleBar();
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
    applyToSelected((c) => setStyleProp(c, 'dashed', active ? null : '1'));
  });

  fontSizeSel.addEventListener('change', () => {
    applyToSelected((c) => setStyleProp(c, 'fontSize', fontSizeSel.value));
  });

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
    if (st.rhombus === '1') {
      return `<svg viewBox="0 0 28 22"><polygon points="14,2 26,11 14,20 2,11" fill="${fill}" stroke="${stroke}" stroke-width="1.6"/></svg>`;
    }
    if (st.ellipse === '1' || st.shape === 'cloud') {
      return `<svg viewBox="0 0 28 22"><ellipse cx="14" cy="11" rx="11" ry="8" fill="${fill}" stroke="${stroke}" stroke-width="1.6"/></svg>`;
    }
    if (st.shape === 'cylinder3') {
      return `<svg viewBox="0 0 28 22"><ellipse cx="14" cy="5.5" rx="9" ry="3" fill="${fill}" stroke="${stroke}" stroke-width="1.5"/><path d="M5 5.5v11c0 1.7 4 3 9 3s9-1.3 9-3v-11" fill="none" stroke="${stroke}" stroke-width="1.5"/></svg>`;
    }
    if (st.text === '1') {
      return `<svg viewBox="0 0 28 22"><text x="14" y="16" text-anchor="middle" font-size="14" font-weight="700" fill="currentColor">T</text></svg>`;
    }
    return `<svg viewBox="0 0 28 22"><rect x="3" y="4" width="22" height="14" rx="${st.rounded === '1' ? 4 : 1}" fill="${fill}" stroke="${stroke}" stroke-width="1.6" stroke-dasharray="${st.dashed === '1' ? '3 2' : 'none'}"/></svg>`;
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
  function startInlineEdit(cell) {
    commitInlineEdit();
    state.editingCellId = cell.id;
    let cx, cy, w, h;
    if (cell.kind === 'vertex') {
      const sc = worldToScreen(cell.x, cell.y);
      cx = sc.x;
      cy = sc.y;
      w = Math.max(96, cell.width * state.scale);
      h = Math.max(32, Math.min(cell.height * state.scale, 90));
      cy = sc.y + Math.max(0, (cell.height * state.scale - h) / 2);
    } else {
      const { labelPos } = computeEdgePath(cell);
      const sc = worldToScreen(labelPos.x, labelPos.y);
      w = 130;
      h = 34;
      cx = sc.x - w / 2;
      cy = sc.y - h / 2;
    }

    const stageRect = document.getElementById('wb-stage').getBoundingClientRect();
    inlineEditor.style.left = `${Math.max(8, cx - stageRect.left)}px`;
    inlineEditor.style.top = `${Math.max(8, cy - stageRect.top)}px`;
    inlineEditor.style.width = `${w}px`;
    inlineEditor.style.height = `${h}px`;
    inlineEditor.value = cell.value || '';
    inlineEditor.classList.remove('wb-hidden');
    inlineEditor.focus();
    inlineEditor.select();
  }

  function commitInlineEdit() {
    if (!state.editingCellId) return;
    const cell = findCell(state.editingCellId);
    const nextVal = inlineEditor.value;
    state.editingCellId = null;
    inlineEditor.classList.add('wb-hidden');
    if (cell && cell.value !== nextVal) {
      cell.value = nextVal;
      pushHistory();
      renderAll();
      scheduleEmitXML();
    }
  }

  inlineEditor.addEventListener('blur', commitInlineEdit);
  inlineEditor.addEventListener('keydown', (ev) => {
    if (ev.key === 'Escape') {
      state.editingCellId = null;
      inlineEditor.classList.add('wb-hidden');
      ev.stopPropagation();
    } else if (ev.key === 'Enter' && !ev.shiftKey) {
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
    const selectedVertices = [...state.selectedIds].map(findCell).filter((c) => c && c.kind === 'vertex');
    if (selectedVertices.length === 0) return;
    const newIds = new Set();
    for (const v of selectedVertices) {
      const copy = JSON.parse(JSON.stringify(v));
      copy.id = makeCellId('item');
      copy.x += 24;
      copy.y += 24;
      state.cells.push(copy);
      newIds.add(copy.id);
    }
    state.selectedIds = newIds;
    pushHistory();
    renderAll();
    updateStyleBar();
    scheduleEmitXML();
  }

  function deleteSelection() {
    if (state.selectedIds.size === 0) return;
    const doomed = new Set(state.selectedIds);
    state.cells = state.cells.filter((c) => {
      if (doomed.has(c.id)) return false;
      if (c.kind === 'edge' && (doomed.has(c.source) || doomed.has(c.target))) return false;
      return true;
    });
    state.selectedIds.clear();
    pushHistory();
    renderAll();
    updateStyleBar();
    scheduleEmitXML();
  }

  function reorderSelection(front) {
    if (state.selectedIds.size === 0) return;
    const picked = state.cells.filter((c) => state.selectedIds.has(c.id));
    const rest = state.cells.filter((c) => !state.selectedIds.has(c.id));
    state.cells = front ? [...rest, ...picked] : [...picked, ...rest];
    pushHistory();
    renderAll();
    scheduleEmitXML();
  }

  document.getElementById('wb-duplicate').addEventListener('click', duplicateSelection);
  document.getElementById('wb-delete').addEventListener('click', deleteSelection);
  document.getElementById('wb-front').addEventListener('click', () => reorderSelection(true));
  document.getElementById('wb-back').addEventListener('click', () => reorderSelection(false));
  snapBtn.addEventListener('click', () => {
    state.snapToGrid = !state.snapToGrid;
    snapBtn.classList.toggle('active', state.snapToGrid);
  });

  // Hit Testing Helpers
  function vertexAtPoint(pt) {
    for (let i = state.cells.length - 1; i >= 0; i -= 1) {
      const c = state.cells[i];
      if (c.kind === 'vertex' && pt.x >= c.x && pt.x <= c.x + c.width && pt.y >= c.y && pt.y <= c.y + c.height) {
        return c;
      }
    }
    return null;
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
      const box = addItemFromStencil(STENCILS[0].items[10], worldPt.x - 60, worldPt.y - 18);
      startInlineEdit(box);
      return;
    }

    if (state.tool === 'sticky') {
      const note = addItemFromStencil(STENCILS[0].items[9], worldPt.x - 78, worldPt.y - 56);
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

    // Check edge endpoint handle
    const edgeEndTarget = ev.target.closest('[data-edge-end]');
    if (edgeEndTarget) {
      const cell = findCell(edgeEndTarget.getAttribute('data-cell-id'));
      if (cell) {
        svgEl.setPointerCapture(ev.pointerId);
        state.interaction = {
          mode: 'dragEdgeEnd',
          cellId: cell.id,
          endType: edgeEndTarget.getAttribute('data-edge-end')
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

    // Check existing item hit
    const cellTarget = ev.target.closest('[data-cell-id]');
    if (cellTarget) {
      const cellId = cellTarget.getAttribute('data-cell-id');
      const cell = findCell(cellId);
      if (cell) {
        if (ev.shiftKey) {
          if (state.selectedIds.has(cellId)) state.selectedIds.delete(cellId);
          else state.selectedIds.add(cellId);
          renderAll();
          updateStyleBar();
          return;
        }
        if (!state.selectedIds.has(cellId)) {
          state.selectedIds = new Set([cellId]);
        }
        renderAll();
        updateStyleBar();

        if (cell.kind === 'vertex') {
          const origPositions = {};
          for (const sid of state.selectedIds) {
            const sc = findCell(sid);
            if (sc && sc.kind === 'vertex') origPositions[sid] = { x: sc.x, y: sc.y };
          }
          svgEl.setPointerCapture(ev.pointerId);
          state.interaction = {
            mode: 'move',
            startPt: worldPt,
            origPositions,
            moved: false
          };
        }
        return;
      }
    }

    // Empty canvas click -> marquee selection
    if (!ev.shiftKey) {
      state.selectedIds.clear();
      renderAll();
      updateStyleBar();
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
      Object.entries(inter.origPositions).forEach(([id, orig]) => {
        const c = findCell(id);
        if (c) {
          c.x = snapValue(orig.x + dx);
          c.y = snapValue(orig.y + dy);
        }
      });
      renderAll();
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
        'marker-end': 'url(#wb-arrow-end)'
      }));
      return;
    }

    if (inter.mode === 'dragEdgeEnd') {
      const edge = findCell(inter.cellId);
      if (!edge) return;
      const hoverV = vertexAtPoint(worldPt);
      if (inter.endType === 'source') {
        edge.source = hoverV && hoverV.id !== edge.target ? hoverV.id : null;
        edge.sourcePoint = { x: snapValue(worldPt.x), y: snapValue(worldPt.y) };
      } else {
        edge.target = hoverV && hoverV.id !== edge.source ? hoverV.id : null;
        edge.targetPoint = { x: snapValue(worldPt.x), y: snapValue(worldPt.y) };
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
          style: `edgeStyle=orthogonalEdgeStyle;rounded=1;strokeColor=${isDark ? '#cbd5e1' : '#334155'};strokeWidth=2;endArrow=classic;fontSize=11;`,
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
          if (c.kind === 'vertex') {
            if (c.x < x2 && c.x + c.width > x1 && c.y < y2 && c.y + c.height > y1) {
              state.selectedIds.add(c.id);
            }
          }
        }
      }
      renderAll();
      updateStyleBar();
      return;
    }

    if (inter.moved || inter.resized) {
      pushHistory();
      scheduleEmitXML();
    }
  });

  svgEl.addEventListener('dblclick', (ev) => {
    const cellTarget = ev.target.closest('[data-cell-id]');
    if (cellTarget) {
      const cell = findCell(cellTarget.getAttribute('data-cell-id'));
      if (cell) startInlineEdit(cell);
      return;
    }
    const worldPt = clientToWorld(ev.clientX, ev.clientY);
    const created = addItemFromStencil(STENCILS[0].items[1], worldPt.x - 75, worldPt.y - 35);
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

  // Keyboard Shortcuts
  window.addEventListener('keydown', (ev) => {
    if (document.activeElement === inlineEditor || document.activeElement === paletteSearchEl) return;
    if (ev.code === 'Space') {
      state.spaceHeld = true;
      svgEl.style.cursor = 'grab';
    }
    const mod = ev.metaKey || ev.ctrlKey;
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
      state.clipboard = [...state.selectedIds].map(findCell).filter((c) => c && c.kind === 'vertex');
      return;
    }
    if (mod && ev.key.toLowerCase() === 'v' && state.clipboard.length > 0) {
      ev.preventDefault();
      const newIds = new Set();
      state.clipboard.forEach((v) => {
        const copy = JSON.parse(JSON.stringify(v));
        copy.id = makeCellId('item');
        copy.x += 28;
        copy.y += 28;
        state.cells.push(copy);
        newIds.add(copy.id);
      });
      state.selectedIds = newIds;
      pushHistory();
      renderAll();
      updateStyleBar();
      scheduleEmitXML();
      return;
    }
    if (ev.key === 'Delete' || ev.key === 'Backspace') {
      ev.preventDefault();
      deleteSelection();
      return;
    }
    if (['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(ev.key) && state.selectedIds.size > 0) {
      ev.preventDefault();
      const step = ev.shiftKey ? 20 : 4;
      const dx = ev.key === 'ArrowLeft' ? -step : (ev.key === 'ArrowRight' ? step : 0);
      const dy = ev.key === 'ArrowUp' ? -step : (ev.key === 'ArrowDown' ? step : 0);
      for (const sid of state.selectedIds) {
        const c = findCell(sid);
        if (c && c.kind === 'vertex') {
          c.x += dx;
          c.y += dy;
        }
      }
      pushHistory();
      renderAll();
      scheduleEmitXML();
      return;
    }
    if (mod) return;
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
      default: break;
    }
  });

  window.addEventListener('keyup', (ev) => {
    if (ev.code === 'Space') {
      state.spaceHeld = false;
      svgEl.style.cursor = state.tool === 'pan' ? 'grab' : 'default';
    }
  });

  // Host Bridge Functions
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
        elementCount: cells.length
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
    document.body.className = 'backdrop-' + normalized;
    renderAll();
  };

  window.setSnapToGrid = function (enabled) {
    state.snapToGrid = !!enabled;
    snapBtn.classList.toggle('active', state.snapToGrid);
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

    const defsClone = document.getElementById('wb-defs').cloneNode(true);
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
    return JSON.stringify({
      hasSVG: !!document.querySelector('#wb-layer-items > g'),
      elementCount: state.cells.length,
      tool: state.tool,
      snapToGrid: state.snapToGrid,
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

  // Initialize
  buildPalette('');
  applyViewportTransform();
})();
