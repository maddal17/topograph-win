(function () {
  'use strict';

  const SVG_NS = 'http://www.w3.org/2000/svg';

  const HEADER_COLORS = [
    '#2563EB', '#0891B2', '#059669', '#7C3AED',
    '#D97706', '#DC2626', '#DB2777', '#475569'
  ];

  const DIALECT_TYPES = {
    postgresql: ['uuid', 'bigint', 'integer', 'smallint', 'varchar(255)', 'varchar(64)', 'char(3)', 'text', 'numeric(19,4)', 'boolean', 'timestamptz', 'timestamp', 'date', 'jsonb', 'bytea'],
    mysql: ['CHAR(36)', 'BIGINT', 'INT', 'SMALLINT', 'VARCHAR(255)', 'VARCHAR(64)', 'CHAR(3)', 'TEXT', 'DECIMAL(19,4)', 'TINYINT(1)', 'DATETIME(6)', 'TIMESTAMP', 'DATE', 'JSON', 'BLOB'],
    sqlserver: ['UNIQUEIDENTIFIER', 'BIGINT', 'INT', 'SMALLINT', 'NVARCHAR(255)', 'NVARCHAR(64)', 'NCHAR(3)', 'NVARCHAR(MAX)', 'DECIMAL(19,4)', 'BIT', 'DATETIMEOFFSET', 'DATETIME2', 'DATE', 'VARBINARY(MAX)'],
    oracle: ['RAW(16)', 'NUMBER(19)', 'NUMBER(10)', 'NUMBER(5)', 'VARCHAR2(255)', 'VARCHAR2(64)', 'CHAR(3)', 'CLOB', 'NUMBER(19,4)', 'NUMBER(1)', 'TIMESTAMP WITH TIME ZONE', 'TIMESTAMP', 'DATE', 'BLOB'],
    sqlite: ['TEXT', 'INTEGER', 'REAL', 'NUMERIC', 'BLOB']
  };

  // DOM References
  const sidebarEl = document.getElementById('erd-sidebar');
  const outlineEl = document.getElementById('erd-outline');
  const searchEl = document.getElementById('erd-search');
  const statsBadgeEl = document.getElementById('erd-stats-badge');
  const sidebarCollapseBtn = document.getElementById('erd-sidebar-collapse');
  const sidebarExpandBtn = document.getElementById('erd-sidebar-expand');
  const svgEl = document.getElementById('erd-svg');
  const defsEl = document.getElementById('erd-defs');
  const viewportEl = document.getElementById('erd-viewport');
  const groupsLayer = document.getElementById('erd-layer-groups');
  const relationsLayer = document.getElementById('erd-layer-relations');
  const tablesLayer = document.getElementById('erd-layer-tables');
  const overlayLayer = document.getElementById('erd-layer-overlay');
  const tooltipEl = document.getElementById('erd-tooltip');

  const btnAddTable = document.getElementById('erd-btn-add-table');
  const btnSidebarAddTable = document.getElementById('erd-sidebar-add-table');
  const btnSidebarAddEnum = document.getElementById('erd-sidebar-add-enum');
  const btnComposer = document.getElementById('erd-btn-composer');
  const btnLinkMode = document.getElementById('erd-btn-link-mode');
  const btnAutoLayout = document.getElementById('erd-btn-autolayout');
  const btnFormat = document.getElementById('erd-btn-format');
  const btnSyntaxSQL = document.getElementById('erd-syntax-sql');
  const btnSyntaxDBML = document.getElementById('erd-syntax-dbml');
  const dialectSelect = document.getElementById('erd-dialect-select');
  const btnUndo = document.getElementById('erd-btn-undo');
  const btnRedo = document.getElementById('erd-btn-redo');
  const btnPUML = document.getElementById('erd-btn-puml');

  // Composer Modal DOM
  const composerBackdrop = document.getElementById('erd-composer-backdrop');
  const composerInput = document.getElementById('erd-composer-input');
  const composerPreview = document.getElementById('erd-composer-preview');
  const composerPreviewTitle = document.getElementById('erd-composer-preview-title');
  const composerSummary = document.getElementById('erd-composer-summary');
  const composerReplaceChk = document.getElementById('erd-composer-replace');
  const composerCloseBtn = document.getElementById('erd-composer-close');
  const composerCancelBtn = document.getElementById('erd-composer-cancel');
  const composerApplyBtn = document.getElementById('erd-composer-apply');

  // FK Modal DOM
  const fkBackdrop = document.getElementById('erd-fk-backdrop');
  const fkCardSel = document.getElementById('erd-fk-cardinality');
  const fkFromTableSel = document.getElementById('erd-fk-from-table');
  const fkFromColInput = document.getElementById('erd-fk-from-col');
  const fkFromColsList = document.getElementById('erd-fk-from-cols-list');
  const fkToTableSel = document.getElementById('erd-fk-to-table');
  const fkToColSel = document.getElementById('erd-fk-to-col');
  const fkJoinWrap = document.getElementById('erd-fk-join-wrap');
  const fkJoinNameInput = document.getElementById('erd-fk-join-name');
  const fkOnDeleteSel = document.getElementById('erd-fk-on-delete');
  const fkOnUpdateSel = document.getElementById('erd-fk-on-update');
  const fkNameInput = document.getElementById('erd-fk-name');
  const fkNotNullChk = document.getElementById('erd-fk-not-null');
  const fkCreateIdxChk = document.getElementById('erd-fk-create-idx');
  const fkCloseBtn = document.getElementById('erd-fk-close');
  const fkCancelBtn = document.getElementById('erd-fk-cancel');
  const fkConfirmBtn = document.getElementById('erd-fk-confirm');

  // Column Modal DOM
  const colBackdrop = document.getElementById('erd-col-backdrop');
  const colModalTitle = document.getElementById('erd-col-modal-title');
  const colNameInput = document.getElementById('erd-col-name');
  const colTypeInput = document.getElementById('erd-col-type');
  const typePresetsList = document.getElementById('erd-type-presets');
  const colPkChk = document.getElementById('erd-col-pk');
  const colNnChk = document.getElementById('erd-col-nn');
  const colUqChk = document.getElementById('erd-col-uq');
  const colAiChk = document.getElementById('erd-col-ai');
  const colDefaultInput = document.getElementById('erd-col-default');
  const colNoteInput = document.getElementById('erd-col-note');
  const colDeleteBtn = document.getElementById('erd-col-delete');
  const colCloseBtn = document.getElementById('erd-col-close');
  const colCancelBtn = document.getElementById('erd-col-cancel');
  const colSaveBtn = document.getElementById('erd-col-save');

  // Measure canvas for crisp table card widths
  const measureCanvas = document.createElement('canvas');
  const measureCtx = measureCanvas.getContext('2d');
  function measureTextWidth(text, font) {
    if (!measureCtx) return String(text || '').length * 7.2;
    measureCtx.font = font || '12px ui-monospace, SFMono-Regular, Menlo, monospace';
    return measureCtx.measureText(String(text || '')).width;
  }

  // Canonical State
  const state = {
    docIdentity: '',
    importRevision: 0,
    syntax: 'sql', // 'sql' | 'dbml'
    dialect: 'postgresql', // 'postgresql' | 'mysql' | 'sqlserver' | 'oracle' | 'sqlite'
    backdrop: 'grid',
    scale: 1,
    panX: 40,
    panY: 64,
    model: {
      tables: [],
      relations: [],
      enums: [],
      groups: []
    },
    viewOptions: {
      showTypes: true,
      showConstraints: true,
      showIndexes: true,
      showEnums: true,
      routing: 'orthogonal' // 'orthogonal' | 'curved'
    },
    selectedType: 'none', // 'none' | 'table' | 'relation' | 'enum'
    selectedId: '',
    hoveredTableId: '',
    hoveredRelId: '',
    linkMode: false,
    linkPendingSource: null, // { tableName, colName }
    dragState: null,
    spacePressed: false,
    searchQuery: '',
    history: [],
    historyIndex: -1,
    suppressEmit: false,
    emitTimer: null,
    editingColumnCtx: null, // { tableName, colIndex }
    cardGeometry: new Map(), // tableKey -> { x, y, width, height, colYMap: Map<colLower, y> }
    enumGeometry: new Map()  // enumKey -> { x, y, width, height }
  };

  // MARK: - Host Bridge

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

  // MARK: - Helpers

  function normalizeId(raw) {
    return String(raw || '')
      .trim()
      .replace(/^["`\[](.*)["`\]]$/, '$1')
      .trim();
  }

  function splitQualifiedName(raw) {
    const cleaned = String(raw || '').trim();
    const parts = [];
    let buf = '';
    let inQuote = null;
    for (let i = 0; i < cleaned.length; i += 1) {
      const ch = cleaned[i];
      if (inQuote) {
        if ((inQuote === '[' && ch === ']') || ch === inQuote) {
          inQuote = null;
        } else {
          buf += ch;
        }
      } else if (ch === '"' || ch === '`' || ch === '[') {
        inQuote = ch;
      } else if (ch === '.') {
        if (buf.trim()) parts.push(buf.trim());
        buf = '';
      } else {
        buf += ch;
      }
    }
    if (buf.trim()) parts.push(buf.trim());
    if (parts.length >= 2) {
      return { schema: parts[parts.length - 2], name: parts[parts.length - 1] };
    }
    return { schema: '', name: parts[0] || cleaned };
  }

  function tableFullKey(schema, name) {
    const s = (schema || '').trim().toLowerCase();
    const n = (name || '').trim().toLowerCase();
    return s ? `${s}.${n}` : n;
  }

  function tableDisplayName(t) {
    return t.schema ? `${t.schema}.${t.name}` : t.name;
  }

  function findTableByRef(refName) {
    if (!refName) return null;
    const { schema, name } = splitQualifiedName(refName);
    const full = tableFullKey(schema, name);
    const exact = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === full);
    if (exact) return exact;
    const byName = state.model.tables.find((t) => t.name.toLowerCase() === name.toLowerCase());
    if (byName) return byName;
    const byAlias = state.model.tables.find((t) => t.alias && t.alias.toLowerCase() === name.toLowerCase());
    return byAlias || null;
  }

  function singularize(word) {
    const w = String(word || '').toLowerCase();
    if (w.endsWith('ies') && w.length > 3) return w.slice(0, -3) + 'y';
    if (w.endsWith('sses') || w.endsWith('xes') || w.endsWith('ches') || w.endsWith('shes')) return w.slice(0, -2);
    if (w.endsWith('s') && !w.endsWith('ss') && !w.endsWith('us') && w.length > 2) return w.slice(0, -1);
    return w;
  }

  function cloneModel(m) {
    return JSON.parse(JSON.stringify(m));
  }

  function escapeSQLString(s) {
    return String(s || '').replace(/'/g, "''");
  }

  function escapeDBMLString(s) {
    return String(s || '').replace(/\\/g, '\\\\').replace(/'/g, "\\'");
  }

  function quoteIdentIfNeeded(name, dialect) {
    if (!name) return '';
    const safe = /^[A-Za-z_][A-Za-z0-9_]*$/.test(name);
    const reserved = new Set(['user', 'order', 'group', 'table', 'index', 'key', 'select', 'from', 'where', 'default', 'check', 'constraint', 'references']);
    if (safe && !reserved.has(name.toLowerCase())) return name;
    if (dialect === 'mysql') return '`' + name + '`';
    if (dialect === 'sqlserver') return `[${name}]`;
    return `"${name}"`;
  }

  function formatQualifiedIdent(schema, name, dialect) {
    const n = quoteIdentIfNeeded(name, dialect);
    if (!schema) return n;
    return `${quoteIdentIfNeeded(schema, dialect)}.${n}`;
  }

  function autoColorForIndex(idx) {
    return HEADER_COLORS[idx % HEADER_COLORS.length];
  }

  function makeUniqueId(prefix) {
    return `${prefix}_${Math.random().toString(36).slice(2, 9)}`;
  }

  // MARK: - Layout Metadata Comment Parsing & Emitting

  function extractLayoutMeta(source) {
    const match = source.match(/(?:--|\/\/)\s*@topograph-layout\s+(\{[^\n]*\})/);
    if (!match) return null;
    try {
      return JSON.parse(match[1]);
    } catch (_) {
      return null;
    }
  }

  function buildLayoutMetaObject() {
    const tablesMeta = {};
    let hasCustom = false;
    for (const t of state.model.tables) {
      const key = tableFullKey(t.schema, t.name);
      const entry = {};
      if (Number.isFinite(t.x) && Number.isFinite(t.y)) {
        entry.x = Math.round(t.x);
        entry.y = Math.round(t.y);
        hasCustom = true;
      }
      if (t.color) {
        entry.color = t.color;
        hasCustom = true;
      }
      if (t.collapsed) {
        entry.collapsed = true;
        hasCustom = true;
      }
      if (t.group) {
        entry.group = t.group;
        hasCustom = true;
      }
      if (Object.keys(entry).length > 0) {
        tablesMeta[key] = entry;
      }
    }
    const enumsMeta = {};
    for (const en of state.model.enums) {
      if (Number.isFinite(en.x) && Number.isFinite(en.y)) {
        enumsMeta[tableFullKey(en.schema, en.name)] = { x: Math.round(en.x), y: Math.round(en.y) };
        hasCustom = true;
      }
    }
    const meta = {
      dialect: state.dialect,
      routing: state.viewOptions.routing
    };
    if (Object.keys(tablesMeta).length > 0) meta.tables = tablesMeta;
    if (Object.keys(enumsMeta).length > 0) meta.enums = enumsMeta;
    return hasCustom || state.dialect !== 'postgresql' || state.viewOptions.routing !== 'orthogonal' ? meta : null;
  }

  // MARK: - SQL Dialect Detection & Type Mapping

  function detectSyntaxFromSource(source, hintSyntax) {
    if (hintSyntax === 'dbml' || hintSyntax === 'sql') {
      // Allow explicit switch unless source clearly contradicts
      const hasSQL = /^\s*(?:create\s+(?:or\s+replace\s+)?(?:unlogged\s+|temp(?:orary)?\s+)?(?:table|type|index|unique\s+index|schema)\b|alter\s+table\b)/im.test(source);
      const hasDBML = /^\s*(?:table\s+[A-Za-z0-9_."`\[\]-]+(?:\s+as\s+[A-Za-z0-9_]+)?(?:\s*\[[^\]]*\])?\s*\{|enum\s+[A-Za-z0-9_."`\[\]-]+\s*\{|ref\b[^:\n]*:)/im.test(source);
      if (hasDBML && !hasSQL) return 'dbml';
      if (hasSQL && !hasDBML) return 'sql';
      return hintSyntax;
    }
    const hasSQL = /^\s*(?:create\s+(?:or\s+replace\s+)?(?:unlogged\s+|temp(?:orary)?\s+)?(?:table|type|index|unique\s+index|schema)\b|alter\s+table\b)/im.test(source);
    const hasDBML = /^\s*(?:table\s+[A-Za-z0-9_."`\[\]-]+(?:\s+as\s+[A-Za-z0-9_]+)?(?:\s*\[[^\]]*\])?\s*\{|enum\s+[A-Za-z0-9_."`\[\]-]+\s*\{|ref\b[^:\n]*:)/im.test(source);
    if (hasDBML && !hasSQL) return 'dbml';
    return 'sql';
  }

  function detectDialectFromSource(source, layoutMeta) {
    if (layoutMeta && layoutMeta.dialect && DIALECT_TYPES[layoutMeta.dialect]) {
      return layoutMeta.dialect;
    }
    const lower = source.slice(0, 12000).toLowerCase();
    if (lower.includes('nvarchar') || lower.includes('uniqueidentifier') || lower.includes('[dbo]') || lower.includes('identity(')) {
      return 'sqlserver';
    }
    if (lower.includes('varchar2') || lower.includes('number(') || lower.includes('clob')) {
      return 'oracle';
    }
    if (lower.includes('auto_increment') || lower.includes('engine=') || lower.includes('tinyint(1)') || /`[a-z_]/i.test(source)) {
      return 'mysql';
    }
    if (lower.includes('autoincrement')) {
      return 'sqlite';
    }
    return 'postgresql';
  }

  function mapTypeForDialect(rawType, targetDialect, enumNamesSet) {
    const t = String(rawType || 'varchar(255)').trim();
    if (!t) return targetDialect === 'sqlite' ? 'TEXT' : 'varchar(255)';
    const lower = t.toLowerCase();
    const baseClean = splitQualifiedName(t).name.toLowerCase();

    if (enumNamesSet && enumNamesSet.has(baseClean)) {
      if (targetDialect === 'postgresql') return t;
      if (targetDialect === 'mysql') return null; // caller emits ENUM(...)
      if (targetDialect === 'sqlserver') return 'NVARCHAR(64)';
      if (targetDialect === 'oracle') return 'VARCHAR2(64)';
      if (targetDialect === 'sqlite') return 'TEXT';
    }

    // Parameterized captures
    const varcharMatch = lower.match(/^(?:n?varchar2?|character\s+varying)\s*\(\s*(\d+|max)\s*\)$/);
    if (varcharMatch) {
      const len = varcharMatch[1];
      if (len === 'max') {
        if (targetDialect === 'postgresql') return 'text';
        if (targetDialect === 'mysql') return 'LONGTEXT';
        if (targetDialect === 'sqlserver') return 'NVARCHAR(MAX)';
        if (targetDialect === 'oracle') return 'CLOB';
        return 'TEXT';
      }
      if (targetDialect === 'postgresql') return `varchar(${len})`;
      if (targetDialect === 'mysql') return `VARCHAR(${len})`;
      if (targetDialect === 'sqlserver') return `NVARCHAR(${len})`;
      if (targetDialect === 'oracle') return `VARCHAR2(${len})`;
      return 'TEXT';
    }

    const charMatch = lower.match(/^n?char\s*\(\s*(\d+)\s*\)$/);
    if (charMatch) {
      const len = charMatch[1];
      if (targetDialect === 'postgresql') return `char(${len})`;
      if (targetDialect === 'mysql') return `CHAR(${len})`;
      if (targetDialect === 'sqlserver') return `NCHAR(${len})`;
      if (targetDialect === 'oracle') return `CHAR(${len})`;
      return 'TEXT';
    }

    const numMatch = lower.match(/^(?:numeric|decimal|number)\s*\(\s*(\d+)(?:\s*,\s*(\d+))?\s*\)$/);
    if (numMatch) {
      const p = numMatch[1];
      const s = numMatch[2];
      const args = s !== undefined ? `${p},${s}` : p;
      if (targetDialect === 'postgresql') return `numeric(${args})`;
      if (targetDialect === 'mysql') return `DECIMAL(${args})`;
      if (targetDialect === 'sqlserver') return `DECIMAL(${args})`;
      if (targetDialect === 'oracle') return `NUMBER(${args})`;
      return 'NUMERIC';
    }

    if (lower === 'uuid' || lower === 'uniqueidentifier' || lower === 'raw(16)' || lower === 'char(36)') {
      if (targetDialect === 'postgresql') return 'uuid';
      if (targetDialect === 'mysql') return 'CHAR(36)';
      if (targetDialect === 'sqlserver') return 'UNIQUEIDENTIFIER';
      if (targetDialect === 'oracle') return 'RAW(16)';
      return 'TEXT';
    }

    if (lower === 'bigint' || lower === 'int8' || lower === 'bigserial') {
      if (targetDialect === 'postgresql') return 'bigint';
      if (targetDialect === 'mysql') return 'BIGINT';
      if (targetDialect === 'sqlserver') return 'BIGINT';
      if (targetDialect === 'oracle') return 'NUMBER(19)';
      return 'INTEGER';
    }

    if (lower === 'integer' || lower === 'int' || lower === 'int4' || lower === 'serial') {
      if (targetDialect === 'postgresql') return 'integer';
      if (targetDialect === 'mysql') return 'INT';
      if (targetDialect === 'sqlserver') return 'INT';
      if (targetDialect === 'oracle') return 'NUMBER(10)';
      return 'INTEGER';
    }

    if (lower === 'smallint' || lower === 'int2' || lower === 'smallserial') {
      if (targetDialect === 'postgresql') return 'smallint';
      if (targetDialect === 'mysql') return 'SMALLINT';
      if (targetDialect === 'sqlserver') return 'SMALLINT';
      if (targetDialect === 'oracle') return 'NUMBER(5)';
      return 'INTEGER';
    }

    if (lower === 'boolean' || lower === 'bool' || lower === 'bit' || lower === 'tinyint(1)' || lower === 'number(1)') {
      if (targetDialect === 'postgresql') return 'boolean';
      if (targetDialect === 'mysql') return 'TINYINT(1)';
      if (targetDialect === 'sqlserver') return 'BIT';
      if (targetDialect === 'oracle') return 'NUMBER(1)';
      return 'INTEGER';
    }

    if (lower === 'timestamptz' || lower === 'timestamp with time zone' || lower === 'datetimeoffset' || lower === 'datetime(6)') {
      if (targetDialect === 'postgresql') return 'timestamptz';
      if (targetDialect === 'mysql') return 'DATETIME(6)';
      if (targetDialect === 'sqlserver') return 'DATETIMEOFFSET';
      if (targetDialect === 'oracle') return 'TIMESTAMP WITH TIME ZONE';
      return 'TEXT';
    }

    if (lower === 'timestamp' || lower === 'datetime' || lower === 'datetime2') {
      if (targetDialect === 'postgresql') return 'timestamp';
      if (targetDialect === 'mysql') return 'DATETIME';
      if (targetDialect === 'sqlserver') return 'DATETIME2';
      if (targetDialect === 'oracle') return 'TIMESTAMP';
      return 'TEXT';
    }

    if (lower === 'date') {
      return targetDialect === 'sqlite' ? 'TEXT' : (targetDialect === 'postgresql' ? 'date' : 'DATE');
    }

    if (lower === 'jsonb' || lower === 'json') {
      if (targetDialect === 'postgresql') return 'jsonb';
      if (targetDialect === 'mysql') return 'JSON';
      if (targetDialect === 'sqlserver') return 'NVARCHAR(MAX)';
      if (targetDialect === 'oracle') return 'CLOB';
      return 'TEXT';
    }

    if (lower === 'text' || lower === 'clob' || lower === 'longtext') {
      if (targetDialect === 'postgresql') return 'text';
      if (targetDialect === 'mysql') return 'TEXT';
      if (targetDialect === 'sqlserver') return 'NVARCHAR(MAX)';
      if (targetDialect === 'oracle') return 'CLOB';
      return 'TEXT';
    }

    if (lower === 'bytea' || lower === 'blob' || lower === 'varbinary(max)') {
      if (targetDialect === 'postgresql') return 'bytea';
      if (targetDialect === 'mysql') return 'BLOB';
      if (targetDialect === 'sqlserver') return 'VARBINARY(MAX)';
      if (targetDialect === 'oracle') return 'BLOB';
      return 'BLOB';
    }

    return t;
  }

  function mapDefaultForDialect(defaultVal, targetDialect) {
    if (defaultVal === undefined || defaultVal === null || defaultVal === '') return '';
    const d = String(defaultVal).trim();
    const lower = d.toLowerCase();
    if (lower === 'gen_random_uuid()' || lower === 'uuid_generate_v4()' || lower === 'newid()' || lower === 'sys_guid()' || lower === '(uuid())') {
      if (targetDialect === 'postgresql') return 'gen_random_uuid()';
      if (targetDialect === 'mysql') return '(UUID())';
      if (targetDialect === 'sqlserver') return 'NEWID()';
      if (targetDialect === 'oracle') return 'SYS_GUID()';
      return '';
    }
    if (lower === 'now()' || lower === 'current_timestamp' || lower === 'sysdatetimeoffset()' || lower === 'systimestamp' || lower === 'getutcdate()') {
      if (targetDialect === 'postgresql') return 'now()';
      if (targetDialect === 'mysql') return 'CURRENT_TIMESTAMP';
      if (targetDialect === 'sqlserver') return 'SYSDATETIMEOFFSET()';
      if (targetDialect === 'oracle') return 'SYSTIMESTAMP';
      return "datetime('now')";
    }
    return d;
  }

  // MARK: - SQL DDL Parser (PostgreSQL, MySQL, SQL Server, Oracle, SQLite)

  function splitSQLStatements(source) {
    const stmts = [];
    let current = '';
    let startLine = 1;
    let line = 1;
    let hasContent = false;
    let i = 0;
    const len = source.length;

    while (i < len) {
      const ch = source[i];
      const next = i + 1 < len ? source[i + 1] : '';

      if (ch === '\n') {
        if (hasContent) current += ch;
        line += 1;
        i += 1;
        continue;
      }

      // Line comment --
      if (ch === '-' && next === '-') {
        i += 2;
        while (i < len && source[i] !== '\n') i += 1;
        continue;
      }

      // Block comment /* ... */
      if (ch === '/' && next === '*') {
        i += 2;
        while (i < len) {
          if (source[i] === '\n') line += 1;
          if (source[i] === '*' && i + 1 < len && source[i + 1] === '/') {
            i += 2;
            break;
          }
          i += 1;
        }
        continue;
      }

      // Single quoted string
      if (ch === "'") {
        if (!hasContent) { hasContent = true; startLine = line; }
        current += ch;
        i += 1;
        while (i < len) {
          const c = source[i];
          if (c === '\n') line += 1;
          current += c;
          if (c === '\\' && i + 1 < len) {
            i += 1;
            current += source[i];
            i += 1;
            continue;
          }
          if (c === "'") {
            if (i + 1 < len && source[i + 1] === "'") {
              current += "'";
              i += 2;
              continue;
            }
            i += 1;
            break;
          }
          i += 1;
        }
        continue;
      }

      // Double-quoted or backtick identifier
      if (ch === '"' || ch === '`') {
        const q = ch;
        if (!hasContent) { hasContent = true; startLine = line; }
        current += ch;
        i += 1;
        while (i < len) {
          const c = source[i];
          if (c === '\n') line += 1;
          current += c;
          if (c === q) {
            if (i + 1 < len && source[i + 1] === q) {
              current += q;
              i += 2;
              continue;
            }
            i += 1;
            break;
          }
          i += 1;
        }
        continue;
      }

      // PostgreSQL dollar-quoted block: $$ ... $$ or $tag$ ... $tag$
      if (ch === '$') {
        const tagMatch = source.slice(i).match(/^\$[A-Za-z0-9_]*\$/);
        if (tagMatch) {
          const tag = tagMatch[0];
          if (!hasContent) { hasContent = true; startLine = line; }
          const endIdx = source.indexOf(tag, i + tag.length);
          const chunk = endIdx >= 0 ? source.slice(i, endIdx + tag.length) : source.slice(i);
          for (let k = 0; k < chunk.length; k += 1) {
            if (chunk[k] === '\n') line += 1;
          }
          current += chunk;
          i = endIdx >= 0 ? endIdx + tag.length : len;
          continue;
        }
      }

      if (ch === ';') {
        if (current.trim()) {
          stmts.push({ text: current.trim(), line: startLine });
        }
        current = '';
        hasContent = false;
        i += 1;
        continue;
      }

      if (!hasContent && !/\s/.test(ch)) {
        hasContent = true;
        startLine = line;
      }
      if (hasContent) current += ch;
      i += 1;
    }

    if (current.trim()) {
      stmts.push({ text: current.trim(), line: startLine });
    }
    return stmts;
  }

  function extractParenBody(str, openIdx) {
    let depth = 0;
    let inQuote = null;
    for (let i = openIdx; i < str.length; i += 1) {
      const ch = str[i];
      if (inQuote) {
        if (ch === '\\' && inQuote === "'") { i += 1; continue; }
        if (ch === inQuote) {
          if (str[i + 1] === inQuote) { i += 1; continue; }
          inQuote = null;
        }
        continue;
      }
      if (ch === "'" || ch === '"' || ch === '`') {
        inQuote = ch;
        continue;
      }
      if (ch === '(') depth += 1;
      else if (ch === ')') {
        depth -= 1;
        if (depth === 0) {
          return { body: str.slice(openIdx + 1, i), endIdx: i };
        }
      }
    }
    return { body: str.slice(openIdx + 1), endIdx: str.length - 1 };
  }

  function splitTopLevelCommas(body, baseLine) {
    const items = [];
    let buf = '';
    let depth = 0;
    let inQuote = null;
    let line = baseLine;
    let itemLine = baseLine;
    let started = false;

    for (let i = 0; i < body.length; i += 1) {
      const ch = body[i];
      if (ch === '\n') line += 1;

      if (inQuote) {
        buf += ch;
        if (ch === '\\' && inQuote === "'") {
          if (i + 1 < body.length) { i += 1; buf += body[i]; }
          continue;
        }
        if (ch === inQuote) {
          if (body[i + 1] === inQuote) { i += 1; buf += ch; continue; }
          inQuote = null;
        }
        continue;
      }

      if (ch === "'" || ch === '"' || ch === '`') {
        if (!started) { started = true; itemLine = line; }
        inQuote = ch;
        buf += ch;
        continue;
      }

      if (ch === '(') {
        if (!started) { started = true; itemLine = line; }
        depth += 1;
        buf += ch;
        continue;
      }
      if (ch === ')') {
        depth = Math.max(0, depth - 1);
        buf += ch;
        continue;
      }

      if (ch === ',' && depth === 0) {
        if (buf.trim()) items.push({ text: buf.trim(), line: itemLine });
        buf = '';
        started = false;
        continue;
      }

      if (!started && !/\s/.test(ch)) {
        started = true;
        itemLine = line;
      }
      if (started) buf += ch;
    }

    if (buf.trim()) {
      items.push({ text: buf.trim(), line: itemLine });
    }
    return items;
  }

  function parseColumnNameList(rawList) {
    return splitTopLevelCommas(rawList, 1)
      .map((item) => {
        // Strip ASC/DESC/NULLS LAST or functional parens gently
        const cleaned = item.text.replace(/\s+(?:asc|desc|nulls\s+first|nulls\s+last)\b.*$/i, '').trim();
        return normalizeId(cleaned);
      })
      .filter(Boolean);
  }

  function parseOnAction(text, keyword) {
    const re = new RegExp(`\\bON\\s+${keyword}\\s+(NO\\s+ACTION|CASCADE|SET\\s+NULL|SET\\s+DEFAULT|RESTRICT)\\b`, 'i');
    const m = text.match(re);
    return m ? m[1].replace(/\s+/g, ' ').toUpperCase() : 'NO ACTION';
  }

  function extractDefaultExpression(rest) {
    const m = rest.match(/\bDEFAULT\s+/i);
    if (!m) return { defaultValue: '', remaining: rest };
    const start = m.index + m[0].length;
    let i = start;
    let depth = 0;
    let inQuote = null;
    while (i < rest.length) {
      const ch = rest[i];
      if (inQuote) {
        if (ch === '\\' && inQuote === "'") { i += 2; continue; }
        if (ch === inQuote) {
          if (rest[i + 1] === inQuote) { i += 2; continue; }
          inQuote = null;
        }
        i += 1;
        continue;
      }
      if (ch === "'" || ch === '"') {
        inQuote = ch;
        i += 1;
        continue;
      }
      if (ch === '(') { depth += 1; i += 1; continue; }
      if (ch === ')') {
        if (depth === 0) break;
        depth -= 1;
        i += 1;
        continue;
      }
      if (depth === 0 && /\s/.test(ch)) {
        const ahead = rest.slice(i).trimStart();
        if (/^(?:NOT\s+NULL|NULL|PRIMARY\s+KEY|UNIQUE|REFERENCES|CHECK|CONSTRAINT|COMMENT|AUTO_INCREMENT|AUTOINCREMENT|IDENTITY|GENERATED|COLLATE)\b/i.test(ahead)) {
          break;
        }
      }
      i += 1;
    }
    const expr = rest.slice(start, i).trim();
    const cleaned = rest.slice(0, m.index) + ' ' + rest.slice(i);
    return { defaultValue: expr, remaining: cleaned };
  }

  function parseSQLColumnDefinition(entryText, line, table, relationsOut) {
    // Extract first identifier
    const identMatch = entryText.match(/^("(?:""|[^"])*"|`[^`]*`|\[[^\]]*\]|[A-Za-z_][A-Za-z0-9_$]*)\s+([\s\S]+)$/);
    if (!identMatch) return null;
    const colName = normalizeId(identMatch[1]);
    let rest = identMatch[2].trim();

    // Parse data type (supports multi-word types like "character varying(255)", "timestamp(6) with time zone", "int unsigned", "text[]", "enum('a','b')")
    let typeStr = '';
    const enumInlineMatch = rest.match(/^enum\s*\(([^)]+)\)/i);
    if (enumInlineMatch) {
      typeStr = `enum(${enumInlineMatch[1].trim()})`;
      rest = rest.slice(enumInlineMatch[0].length).trim();
    } else {
      let i = 0;
      let depth = 0;
      const stopRe = /^(?:PRIMARY\s+KEY|NOT\s+NULL|NULL\b|UNIQUE\b|DEFAULT\b|REFERENCES\b|CONSTRAINT\b|CHECK\b|GENERATED\b|AUTO_INCREMENT\b|AUTOINCREMENT\b|IDENTITY\b|COMMENT\b|COLLATE\b|ON\s+UPDATE\b)/i;
      while (i < rest.length) {
        if (depth === 0 && (i === 0 || /\s/.test(rest[i - 1])) && stopRe.test(rest.slice(i))) {
          break;
        }
        const ch = rest[i];
        if (ch === '(') depth += 1;
        else if (ch === ')') depth = Math.max(0, depth - 1);
        typeStr += ch;
        i += 1;
      }
      typeStr = typeStr.trim().replace(/\s+/g, ' ');
      rest = rest.slice(i).trim();
    }

    if (!typeStr) typeStr = 'varchar(255)';

    const defRes = extractDefaultExpression(rest);
    const defaultValue = defRes.defaultValue;
    const flagsText = defRes.remaining;

    const pk = /\bPRIMARY\s+KEY\b/i.test(flagsText);
    const notNull = pk || /\bNOT\s+NULL\b/i.test(flagsText) || /^(?:small|big)?serial$/i.test(typeStr);
    const unique = /\bUNIQUE\b/i.test(flagsText);
    const increment = /\b(?:AUTO_INCREMENT|AUTOINCREMENT|IDENTITY(?:\s*\([^)]*\))?|GENERATED\s+(?:ALWAYS|BY\s+DEFAULT)\s+AS\s+IDENTITY)\b/i.test(flagsText)
      || /^(?:small|big)?serial$/i.test(typeStr);

    let note = '';
    const commentMatch = flagsText.match(/\bCOMMENT\s+'((?:''|\\'|[^'])*)'/i);
    if (commentMatch) {
      note = commentMatch[1].replace(/''/g, "'").replace(/\\'/g, "'");
    }

    let checkExpr = '';
    const checkIdx = flagsText.search(/\bCHECK\s*\(/i);
    if (checkIdx >= 0) {
      const openP = flagsText.indexOf('(', checkIdx);
      if (openP >= 0) {
        checkExpr = extractParenBody(flagsText, openP).body.trim();
      }
    }

    // Inline REFERENCES [schema.]target [(col)]
    const refMatch = flagsText.match(/\bREFERENCES\s+([A-Za-z0-9_."`\[\]-]+)(?:\s*\(([^)]+)\))?/i);
    if (refMatch) {
      const targetRef = splitQualifiedName(refMatch[1]);
      const targetCols = refMatch[2] ? parseColumnNameList(refMatch[2]) : ['id'];
      relationsOut.push({
        id: makeUniqueId('rel'),
        name: `fk_${table.name}_${targetRef.name}`,
        fromSchema: table.schema,
        fromTable: table.name,
        fromColumns: [colName],
        toSchema: targetRef.schema,
        toTable: targetRef.name,
        toColumns: targetCols,
        cardinality: unique ? '1:1' : 'N:1',
        onDelete: parseOnAction(flagsText, 'DELETE'),
        onUpdate: parseOnAction(flagsText, 'UPDATE'),
        line
      });
    }

    return {
      id: makeUniqueId('col'),
      name: colName,
      type: typeStr,
      pk,
      notNull,
      unique,
      increment,
      defaultValue,
      check: checkExpr,
      note,
      line
    };
  }

  function parseSQL(source) {
    const tables = [];
    const relations = [];
    const enums = [];
    const groups = [];
    const tableMap = new Map();

    const stmts = splitSQLStatements(source);

    function getOrFindTable(schema, name) {
      const k = tableFullKey(schema, name);
      if (tableMap.has(k)) return tableMap.get(k);
      const byName = tables.find((t) => t.name.toLowerCase() === name.toLowerCase());
      return byName || null;
    }

    for (const stmt of stmts) {
      const sql = stmt.text;

      // 0. Unwrap PostgreSQL DO $$ BEGIN ... END $$; blocks so idempotent DDL (CREATE TYPE / ALTER TABLE FK) renders in ER diagram
      if (/^DO\s+\$[A-Za-z0-9_]*\$/i.test(sql)) {
        const innerMatch = sql.match(/DO\s+(\$[A-Za-z0-9_]*\$)([\s\S]*)\1/i);
        if (innerMatch) {
          const innerBody = innerMatch[2].replace(/\bBEGIN\b/i, '').replace(/\bEXCEPTION\b[\s\S]*$/i, '').replace(/\bEND\b\s*;?\s*$/i, '').trim();
          const innerStmts = splitSQLStatements(innerBody);
          for (const ist of innerStmts) {
            stmts.push({ text: ist.text, line: stmt.line });
          }
        }
        continue;
      }

      // 1. CREATE TYPE ... AS ENUM (...)
      const enumMatch = sql.match(/^CREATE\s+TYPE\s+([A-Za-z0-9_."`\[\]-]+)\s+AS\s+ENUM\s*\(([\s\S]+)\)$/i);
      if (enumMatch) {
        const { schema, name } = splitQualifiedName(enumMatch[1]);
        const values = [];
        const valRe = /'((?:''|\\'|[^'])*)'/g;
        let vm;
        while ((vm = valRe.exec(enumMatch[2])) !== null) {
          values.push(vm[1].replace(/''/g, "'"));
        }
        enums.push({ id: makeUniqueId('enum'), schema, name, values, note: '', line: stmt.line });
        continue;
      }

      // 2. CREATE TABLE ... (...)
      const createTableMatch = sql.match(/^CREATE\s+(?:OR\s+REPLACE\s+)?(?:UNLOGGED\s+|TEMP(?:ORARY)?\s+|GLOBAL\s+TEMPORARY\s+)?TABLE\s+(?:IF\s+NOT\s+EXISTS\s+)?([A-Za-z0-9_."`\[\]-]+)\s*\(/i);
      if (createTableMatch) {
        const { schema, name } = splitQualifiedName(createTableMatch[1]);
        const openIdx = sql.indexOf('(', createTableMatch[0].length - 1);
        const { body, endIdx } = extractParenBody(sql, openIdx);
        const trailer = sql.slice(endIdx + 1);

        const table = {
          id: makeUniqueId('tbl'),
          schema,
          name,
          alias: '',
          color: autoColorForIndex(tables.length),
          note: '',
          group: '',
          collapsed: false,
          line: stmt.line,
          columns: [],
          indexes: []
        };

        const tableCommentMatch = trailer.match(/\bCOMMENT\s*=?\s*'((?:''|\\'|[^'])*)'/i);
        if (tableCommentMatch) {
          table.note = tableCommentMatch[1].replace(/''/g, "'");
        }

        const headerLinesBeforeBody = sql.slice(0, openIdx).split('\n').length - 1;
        const items = splitTopLevelCommas(body, stmt.line + headerLinesBeforeBody);

        for (const item of items) {
          const text = item.text;
          if (!text) continue;

          // Named constraint prefix
          let constraintName = '';
          let clause = text;
          const cnameMatch = text.match(/^CONSTRAINT\s+([A-Za-z0-9_."`\[\]-]+)\s+([\s\S]+)$/i);
          if (cnameMatch) {
            constraintName = normalizeId(cnameMatch[1]);
            clause = cnameMatch[2].trim();
          }

          // Table-level PRIMARY KEY (...)
          const pkMatch = clause.match(/^PRIMARY\s+KEY\s*(?:CLUSTERED|NONCLUSTERED)?\s*\(([^)]+)\)/i);
          if (pkMatch) {
            const pkCols = parseColumnNameList(pkMatch[1]);
            for (const cName of pkCols) {
              const col = table.columns.find((c) => c.name.toLowerCase() === cName.toLowerCase());
              if (col) { col.pk = true; col.notNull = true; }
            }
            continue;
          }

          // Table-level FOREIGN KEY (...) REFERENCES ...
          const fkMatch = clause.match(/^FOREIGN\s+KEY\s*\(([^)]+)\)\s*REFERENCES\s+([A-Za-z0-9_."`\[\]-]+)(?:\s*\(([^)]+)\))?/i);
          if (fkMatch) {
            const fromCols = parseColumnNameList(fkMatch[1]);
            const targetRef = splitQualifiedName(fkMatch[2]);
            const toCols = fkMatch[3] ? parseColumnNameList(fkMatch[3]) : ['id'];
            const isUniqueSingle = fromCols.length === 1 && table.columns.some((c) => c.name.toLowerCase() === fromCols[0].toLowerCase() && (c.unique || c.pk));
            relations.push({
              id: makeUniqueId('rel'),
              name: constraintName || `fk_${table.name}_${targetRef.name}`,
              fromSchema: table.schema,
              fromTable: table.name,
              fromColumns: fromCols,
              toSchema: targetRef.schema,
              toTable: targetRef.name,
              toColumns: toCols,
              cardinality: isUniqueSingle ? '1:1' : 'N:1',
              onDelete: parseOnAction(clause, 'DELETE'),
              onUpdate: parseOnAction(clause, 'UPDATE'),
              line: item.line
            });
            continue;
          }

          // Table-level UNIQUE [KEY|INDEX] [name] (...)
          const uqMatch = clause.match(/^UNIQUE\s+(?:(?:KEY|INDEX)\s+)?(?:([A-Za-z0-9_."`\[\]-]+)\s*)?\(([^)]+)\)/i);
          if (uqMatch) {
            const uqCols = parseColumnNameList(uqMatch[2]);
            if (uqCols.length === 1) {
              const col = table.columns.find((c) => c.name.toLowerCase() === uqCols[0].toLowerCase());
              if (col) col.unique = true;
            } else if (uqCols.length > 1) {
              table.indexes.push({
                id: makeUniqueId('idx'),
                name: constraintName || normalizeId(uqMatch[1] || '') || `uq_${table.name}_${uqCols.join('_')}`,
                columns: uqCols,
                unique: true,
                type: 'btree',
                where: '',
                line: item.line
              });
            }
            continue;
          }

          // MySQL inline KEY / INDEX
          const keyMatch = clause.match(/^(?:KEY|INDEX)\s+(?:([A-Za-z0-9_."`\[\]-]+)\s*)?\(([^)]+)\)/i);
          if (keyMatch) {
            const idxCols = parseColumnNameList(keyMatch[2]);
            if (idxCols.length > 0) {
              table.indexes.push({
                id: makeUniqueId('idx'),
                name: normalizeId(keyMatch[1] || '') || `idx_${table.name}_${idxCols.join('_')}`,
                columns: idxCols,
                unique: false,
                type: 'btree',
                where: '',
                line: item.line
              });
            }
            continue;
          }

          // Table-level CHECK (...)
          if (/^CHECK\s*\(/i.test(clause)) {
            continue;
          }

          // Column definition
          const col = parseSQLColumnDefinition(text, item.line, table, relations);
          if (col) {
            table.columns.push(col);
          }
        }

        tables.push(table);
        tableMap.set(tableFullKey(schema, name), table);
        continue;
      }

      // 3. ALTER TABLE ... ADD [CONSTRAINT ...] FOREIGN KEY / PRIMARY KEY / UNIQUE / COLUMN
      const alterMatch = sql.match(/^ALTER\s+TABLE\s+(?:ONLY\s+)?(?:IF\s+EXISTS\s+)?([A-Za-z0-9_."`\[\]-]+)\s+([\s\S]+)$/i);
      if (alterMatch) {
        const { schema, name } = splitQualifiedName(alterMatch[1]);
        const targetTable = getOrFindTable(schema, name);
        if (!targetTable) continue;
        const actions = splitTopLevelCommas(alterMatch[2], stmt.line);
        for (const act of actions) {
          const addText = act.text.replace(/^ADD\s+/i, '').trim();
          let cname = '';
          let clause = addText;
          const cm = addText.match(/^CONSTRAINT\s+([A-Za-z0-9_."`\[\]-]+)\s+([\s\S]+)$/i);
          if (cm) { cname = normalizeId(cm[1]); clause = cm[2].trim(); }

          const fkM = clause.match(/^FOREIGN\s+KEY\s*\(([^)]+)\)\s*REFERENCES\s+([A-Za-z0-9_."`\[\]-]+)(?:\s*\(([^)]+)\))?/i);
          if (fkM) {
            const fromCols = parseColumnNameList(fkM[1]);
            const refObj = splitQualifiedName(fkM[2]);
            const toCols = fkM[3] ? parseColumnNameList(fkM[3]) : ['id'];
            relations.push({
              id: makeUniqueId('rel'),
              name: cname || `fk_${targetTable.name}_${refObj.name}`,
              fromSchema: targetTable.schema,
              fromTable: targetTable.name,
              fromColumns: fromCols,
              toSchema: refObj.schema,
              toTable: refObj.name,
              toColumns: toCols,
              cardinality: 'N:1',
              onDelete: parseOnAction(clause, 'DELETE'),
              onUpdate: parseOnAction(clause, 'UPDATE'),
              line: act.line
            });
            continue;
          }

          const pkM = clause.match(/^PRIMARY\s+KEY\s*\(([^)]+)\)/i);
          if (pkM) {
            for (const cName of parseColumnNameList(pkM[1])) {
              const col = targetTable.columns.find((c) => c.name.toLowerCase() === cName.toLowerCase());
              if (col) { col.pk = true; col.notNull = true; }
            }
            continue;
          }

          const uqM = clause.match(/^UNIQUE\s*\(([^)]+)\)/i);
          if (uqM) {
            const cols = parseColumnNameList(uqM[1]);
            if (cols.length === 1) {
              const col = targetTable.columns.find((c) => c.name.toLowerCase() === cols[0].toLowerCase());
              if (col) col.unique = true;
            } else if (cols.length > 1) {
              targetTable.indexes.push({
                id: makeUniqueId('idx'),
                name: cname || `uq_${targetTable.name}_${cols.join('_')}`,
                columns: cols,
                unique: true,
                type: 'btree',
                where: '',
                line: act.line
              });
            }
            continue;
          }

          if (/^COLUMN\s+/i.test(clause)) {
            const col = parseSQLColumnDefinition(clause.replace(/^COLUMN\s+/i, '').trim(), act.line, targetTable, relations);
            if (col) targetTable.columns.push(col);
          }
        }
        continue;
      }

      // 4. CREATE [UNIQUE] INDEX ... ON table (...)
      const idxMatch = sql.match(/^CREATE\s+(UNIQUE\s+)?INDEX\s+(?:CONCURRENTLY\s+)?(?:IF\s+NOT\s+EXISTS\s+)?([A-Za-z0-9_."`\[\]-]+)\s+ON\s+(?:ONLY\s+)?([A-Za-z0-9_."`\[\]-]+)(?:\s+USING\s+([A-Za-z0-9_]+))?\s*\(([^)]+)\)(?:\s+WHERE\s+([\s\S]+))?$/i);
      if (idxMatch) {
        const isUnique = Boolean(idxMatch[1]);
        const idxName = normalizeId(idxMatch[2]);
        const { schema, name } = splitQualifiedName(idxMatch[3]);
        const method = (idxMatch[4] || 'btree').toLowerCase();
        const cols = parseColumnNameList(idxMatch[5]);
        const whereClause = (idxMatch[6] || '').trim();
        const tbl = getOrFindTable(schema, name);
        if (tbl && cols.length > 0) {
          tbl.indexes.push({
            id: makeUniqueId('idx'),
            name: idxName,
            columns: cols,
            unique: isUnique,
            type: method,
            where: whereClause,
            line: stmt.line
          });
        }
        continue;
      }

      // 5. COMMENT ON TABLE / COLUMN
      const commentTblMatch = sql.match(/^COMMENT\s+ON\s+TABLE\s+([A-Za-z0-9_."`\[\]-]+)\s+IS\s+'((?:''|\\'|[^'])*)'$/i);
      if (commentTblMatch) {
        const { schema, name } = splitQualifiedName(commentTblMatch[1]);
        const tbl = getOrFindTable(schema, name);
        if (tbl) tbl.note = commentTblMatch[2].replace(/''/g, "'");
        continue;
      }

      const commentColMatch = sql.match(/^COMMENT\s+ON\s+COLUMN\s+([A-Za-z0-9_."`\[\]-]+)\s+IS\s+'((?:''|\\'|[^'])*)'$/i);
      if (commentColMatch) {
        const parts = commentColMatch[1].split('.').map(normalizeId).filter(Boolean);
        if (parts.length >= 2) {
          const colName = parts[parts.length - 1];
          const tblName = parts[parts.length - 2];
          const schemaName = parts.length >= 3 ? parts[parts.length - 3] : '';
          const tbl = getOrFindTable(schemaName, tblName);
          const col = tbl && tbl.columns.find((c) => c.name.toLowerCase() === colName.toLowerCase());
          if (col) col.note = commentColMatch[2].replace(/''/g, "'");
        }
        continue;
      }
    }

    return { tables, relations, enums, groups };
  }

  // MARK: - DBML Parser

  function parseDBMLSettings(bracketBody) {
    const out = {
      pk: false,
      notNull: false,
      unique: false,
      increment: false,
      defaultValue: '',
      note: '',
      headercolor: '',
      name: '',
      type: '',
      onDelete: 'NO ACTION',
      onUpdate: 'NO ACTION',
      inlineRefs: []
    };
    if (!bracketBody) return out;
    const parts = splitTopLevelCommas(bracketBody, 1);
    for (const p of parts) {
      const raw = p.text.trim();
      const lower = raw.toLowerCase();
      if (lower === 'pk' || lower === 'primary key') out.pk = true;
      else if (lower === 'not null') out.notNull = true;
      else if (lower === 'null') out.notNull = false;
      else if (lower === 'unique') out.unique = true;
      else if (lower === 'increment') out.increment = true;
      else if (/^default\s*:/i.test(raw)) {
        let v = raw.replace(/^default\s*:/i, '').trim();
        if (v.startsWith('`') && v.endsWith('`')) v = v.slice(1, -1);
        out.defaultValue = v;
      } else if (/^note\s*:/i.test(raw)) {
        let v = raw.replace(/^note\s*:/i, '').trim();
        v = v.replace(/^'''|'''$/g, '').replace(/^['"]|['"]$/g, '').replace(/\\'/g, "'");
        out.note = v;
      } else if (/^(?:headercolor|color)\s*:/i.test(raw)) {
        out.headercolor = raw.replace(/^(?:headercolor|color)\s*:/i, '').trim().replace(/^['"]|['"]$/g, '');
      } else if (/^name\s*:/i.test(raw)) {
        out.name = raw.replace(/^name\s*:/i, '').trim().replace(/^['"]|['"]$/g, '');
      } else if (/^type\s*:/i.test(raw)) {
        out.type = raw.replace(/^type\s*:/i, '').trim().replace(/^['"]|['"]$/g, '');
      } else if (/^delete\s*:/i.test(raw)) {
        out.onDelete = raw.replace(/^delete\s*:/i, '').trim().replace(/^['"]|['"]$/g, '').toUpperCase();
      } else if (/^update\s*:/i.test(raw)) {
        out.onUpdate = raw.replace(/^update\s*:/i, '').trim().replace(/^['"]|['"]$/g, '').toUpperCase();
      } else if (/^ref\s*:/i.test(raw)) {
        const refBody = raw.replace(/^ref\s*:/i, '').trim();
        const m = refBody.match(/^(<>|[<>-])\s*([A-Za-z0-9_."`\[\]-]+)\.([A-Za-z0-9_."`\[\]-]+)$/);
        if (m) {
          out.inlineRefs.push({ op: m[1], targetTable: m[2], targetCol: normalizeId(m[3]) });
        }
      }
    }
    return out;
  }

  function mapDBMLOpToCardinality(op) {
    if (op === '>') return 'N:1';
    if (op === '<') return '1:N';
    if (op === '-') return '1:1';
    if (op === '<>') return 'N:M';
    return 'N:1';
  }

  function parseDBMLRefExpression(expr, refName, line, relationsOut) {
    let bracketBody = '';
    let main = expr.trim();
    const bIdx = main.lastIndexOf('[');
    if (bIdx > 0 && main.endsWith(']')) {
      bracketBody = main.slice(bIdx + 1, -1);
      main = main.slice(0, bIdx).trim();
    }
    const settings = parseDBMLSettings(bracketBody);
    const m = main.match(/^([A-Za-z0-9_."`\[\]-]+)\.(?:\(([^)]+)\)|([A-Za-z0-9_."`\[\]-]+))\s*(<>|[<>-])\s*([A-Za-z0-9_."`\[\]-]+)\.(?:\(([^)]+)\)|([A-Za-z0-9_."`\[\]-]+))$/);
    if (!m) return;

    const leftTbl = splitQualifiedName(m[1]);
    const leftCols = m[2] ? parseColumnNameList(m[2]) : [normalizeId(m[3])];
    const op = m[4];
    const rightTbl = splitQualifiedName(m[5]);
    const rightCols = m[6] ? parseColumnNameList(m[6]) : [normalizeId(m[7])];

    let card = mapDBMLOpToCardinality(op);
    if (card === '1:N') {
      // Normalize so fromTable holds the FK column (N side) and toTable is referenced (1 side)
      relationsOut.push({
        id: makeUniqueId('rel'),
        name: refName || `fk_${rightTbl.name}_${leftTbl.name}`,
        fromSchema: rightTbl.schema,
        fromTable: rightTbl.name,
        fromColumns: rightCols,
        toSchema: leftTbl.schema,
        toTable: leftTbl.name,
        toColumns: leftCols,
        cardinality: 'N:1',
        onDelete: settings.onDelete,
        onUpdate: settings.onUpdate,
        line
      });
    } else {
      relationsOut.push({
        id: makeUniqueId('rel'),
        name: refName || `fk_${leftTbl.name}_${rightTbl.name}`,
        fromSchema: leftTbl.schema,
        fromTable: leftTbl.name,
        fromColumns: leftCols,
        toSchema: rightTbl.schema,
        toTable: rightTbl.name,
        toColumns: rightCols,
        cardinality: card,
        onDelete: settings.onDelete,
        onUpdate: settings.onUpdate,
        line
      });
    }
  }

  function stripDBMLInlineComment(line) {
    let inQuote = null;
    for (let i = 0; i < line.length; i += 1) {
      const ch = line[i];
      if (inQuote) {
        if (ch === '\\') { i += 1; continue; }
        if (ch === inQuote) inQuote = null;
      } else if (ch === "'" || ch === '"' || ch === '`') {
        inQuote = ch;
      } else if (ch === '/' && line[i + 1] === '/') {
        return line.slice(0, i).trim();
      }
    }
    return line.trim();
  }

  function parseDBML(source) {
    const tables = [];
    const relations = [];
    const enums = [];
    const groups = [];
    const lines = source.replace(/\r\n/g, '\n').replace(/\r/g, '\n').split('\n');

    let i = 0;
    while (i < lines.length) {
      const rawLine = lines[i];
      const lineNo = i + 1;
      const clean = stripDBMLInlineComment(rawLine);
      i += 1;
      if (!clean) continue;

      // TableGroup name [color: #hex] { ... }
      const tgMatch = clean.match(/^TableGroup\s+([A-Za-z0-9_."`-]+)(?:\s*\[([^\]]*)\])?\s*\{$/i);
      if (tgMatch) {
        const gSettings = parseDBMLSettings(tgMatch[2] || '');
        const groupObj = {
          name: normalizeId(tgMatch[1]),
          color: gSettings.headercolor || '#64748B',
          tables: []
        };
        while (i < lines.length) {
          const inner = stripDBMLInlineComment(lines[i]);
          i += 1;
          if (inner === '}') break;
          if (inner) groupObj.tables.push(normalizeId(inner));
        }
        groups.push(groupObj);
        continue;
      }

      // Enum [schema.]name { ... }
      const enumMatch = clean.match(/^Enum\s+([A-Za-z0-9_."`-]+)\s*\{$/i);
      if (enumMatch) {
        const { schema, name } = splitQualifiedName(enumMatch[1]);
        const values = [];
        while (i < lines.length) {
          const inner = stripDBMLInlineComment(lines[i]);
          i += 1;
          if (inner === '}') break;
          if (!inner) continue;
          const vm = inner.match(/^("[^"]+"|[A-Za-z0-9_-]+)/);
          if (vm) values.push(normalizeId(vm[1]));
        }
        enums.push({ id: makeUniqueId('enum'), schema, name, values, note: '', line: lineNo });
        continue;
      }

      // Standalone Ref [name]: expr
      const refLineMatch = clean.match(/^Ref(?:\s+([A-Za-z0-9_."`-]+))?\s*:\s*(.+)$/i);
      if (refLineMatch) {
        parseDBMLRefExpression(refLineMatch[2], normalizeId(refLineMatch[1] || ''), lineNo, relations);
        continue;
      }

      // Multi-line Ref block
      const refBlockMatch = clean.match(/^Ref(?:\s+([A-Za-z0-9_."`-]+))?\s*\{$/i);
      if (refBlockMatch) {
        const rName = normalizeId(refBlockMatch[1] || '');
        while (i < lines.length) {
          const innerLineNo = i + 1;
          const inner = stripDBMLInlineComment(lines[i]);
          i += 1;
          if (inner === '}') break;
          if (inner) parseDBMLRefExpression(inner, rName, innerLineNo, relations);
        }
        continue;
      }

      // Table [schema.]name [as alias] [settings] { ... }
      const tblMatch = clean.match(/^Table\s+([A-Za-z0-9_."`-]+)(?:\s+as\s+([A-Za-z0-9_]+))?(?:\s*\[([^\]]*)\])?\s*\{$/i);
      if (tblMatch) {
        const { schema, name } = splitQualifiedName(tblMatch[1]);
        const alias = tblMatch[2] || '';
        const tSettings = parseDBMLSettings(tblMatch[3] || '');
        const table = {
          id: makeUniqueId('tbl'),
          schema,
          name,
          alias,
          color: tSettings.headercolor || autoColorForIndex(tables.length),
          note: tSettings.note || '',
          group: '',
          collapsed: false,
          line: lineNo,
          columns: [],
          indexes: []
        };

        while (i < lines.length) {
          const innerLineNo = i + 1;
          const inner = stripDBMLInlineComment(lines[i]);
          i += 1;
          if (!inner) continue;
          if (inner === '}') break;

          // Table Note
          const noteMatch = inner.match(/^Note\s*:\s*'''([\s\S]*?)'''$|^Note\s*:\s*'((?:\\'|[^'])*)'$|^Note\s*:\s*"([^"]*)"$/i);
          if (noteMatch) {
            table.note = (noteMatch[1] ?? noteMatch[2] ?? noteMatch[3] ?? '').replace(/\\'/g, "'");
            continue;
          }
          if (/^Note\s*\{$/i.test(inner)) {
            const noteBuf = [];
            while (i < lines.length) {
              const nl = lines[i].trim();
              i += 1;
              if (nl === '}') break;
              noteBuf.push(nl.replace(/^'''|'''$/g, '').replace(/^['"]|['"]$/g, ''));
            }
            table.note = noteBuf.join(' ').trim();
            continue;
          }

          // Nested indexes { ... }
          if (/^indexes\s*\{$/i.test(inner)) {
            while (i < lines.length) {
              const idxLineNo = i + 1;
              const idxLine = stripDBMLInlineComment(lines[i]);
              i += 1;
              if (idxLine === '}') break;
              if (!idxLine) continue;
              let idxBracket = '';
              let idxExpr = idxLine;
              const ib = idxLine.lastIndexOf('[');
              if (ib > 0 && idxLine.endsWith(']')) {
                idxBracket = idxLine.slice(ib + 1, -1);
                idxExpr = idxLine.slice(0, ib).trim();
              }
              const iSet = parseDBMLSettings(idxBracket);
              let cols = [];
              if (idxExpr.startsWith('(') && idxExpr.endsWith(')')) {
                cols = parseColumnNameList(idxExpr.slice(1, -1));
              } else {
                cols = [normalizeId(idxExpr)];
              }
              if (iSet.pk) {
                for (const cName of cols) {
                  const c = table.columns.find((col) => col.name.toLowerCase() === cName.toLowerCase());
                  if (c) { c.pk = true; c.notNull = true; }
                }
              } else if (cols.length > 0) {
                table.indexes.push({
                  id: makeUniqueId('idx'),
                  name: iSet.name || `${iSet.unique ? 'uq' : 'idx'}_${table.name}_${cols.join('_')}`,
                  columns: cols,
                  unique: iSet.unique,
                  type: iSet.type || 'btree',
                  where: '',
                  line: idxLineNo
                });
              }
            }
            continue;
          }

          // Column line: name type [settings]
          let colBracket = '';
          let colHead = inner;
          const cb = inner.lastIndexOf('[');
          if (cb > 0 && inner.endsWith(']')) {
            colBracket = inner.slice(cb + 1, -1);
            colHead = inner.slice(0, cb).trim();
          }
          const cm = colHead.match(/^("[^"]+"|`[^`]+`|[A-Za-z_][A-Za-z0-9_$]*)\s+([\s\S]+)$/);
          if (!cm) continue;
          const colName = normalizeId(cm[1]);
          const colType = cm[2].trim().replace(/^"|"$/g, '');
          const cSet = parseDBMLSettings(colBracket);

          table.columns.push({
            id: makeUniqueId('col'),
            name: colName,
            type: colType,
            pk: cSet.pk,
            notNull: cSet.pk || cSet.notNull,
            unique: cSet.unique,
            increment: cSet.increment,
            defaultValue: cSet.defaultValue,
            check: '',
            note: cSet.note,
            line: innerLineNo
          });

          for (const ir of cSet.inlineRefs) {
            const targetRef = splitQualifiedName(ir.targetTable);
            const card = mapDBMLOpToCardinality(ir.op);
            if (card === '1:N') {
              relations.push({
                id: makeUniqueId('rel'),
                name: `fk_${targetRef.name}_${table.name}`,
                fromSchema: targetRef.schema,
                fromTable: targetRef.name,
                fromColumns: [ir.targetCol],
                toSchema: table.schema,
                toTable: table.name,
                toColumns: [colName],
                cardinality: 'N:1',
                onDelete: 'NO ACTION',
                onUpdate: 'NO ACTION',
                line: innerLineNo
              });
            } else {
              relations.push({
                id: makeUniqueId('rel'),
                name: `fk_${table.name}_${targetRef.name}`,
                fromSchema: table.schema,
                fromTable: table.name,
                fromColumns: [colName],
                toSchema: targetRef.schema,
                toTable: targetRef.name,
                toColumns: [ir.targetCol],
                cardinality: card,
                onDelete: 'NO ACTION',
                onUpdate: 'NO ACTION',
                line: innerLineNo
              });
            }
          }
        }

        tables.push(table);
        continue;
      }

      // Skip Project block cleanly
      if (/^Project\b.*\{$/i.test(clean)) {
        while (i < lines.length && stripDBMLInlineComment(lines[i]) !== '}') i += 1;
        i += 1;
      }
    }

    // Apply group assignments onto tables
    for (const g of groups) {
      for (const tn of g.tables) {
        const { schema, name } = splitQualifiedName(tn);
        const tbl = tables.find((t) => tableFullKey(t.schema, t.name) === tableFullKey(schema, name) || t.name.toLowerCase() === name.toLowerCase());
        if (tbl) tbl.group = g.name;
      }
    }

    return { tables, relations, enums, groups };
  }

  // MARK: - Auto-Naming, Emitters (SQL, DBML, PlantUML ER)

  function autoNameConstraintsAndIndexes(model) {
    const usedFK = new Set();
    for (const r of model.relations) {
      let base = `fk_${r.fromTable}_${r.toTable}`;
      if (usedFK.has(base.toLowerCase())) {
        base = `fk_${r.fromTable}_${r.fromColumns.join('_')}_${r.toTable}`;
      }
      let candidate = base;
      let n = 2;
      while (usedFK.has(candidate.toLowerCase())) {
        candidate = `${base}_${n}`;
        n += 1;
      }
      usedFK.add(candidate.toLowerCase());
      r.name = candidate;
    }

    for (const t of model.tables) {
      const usedIdx = new Set();
      for (const idx of t.indexes) {
        const prefix = idx.unique ? 'uq' : 'idx';
        let base = `${prefix}_${t.name}_${idx.columns.join('_')}`;
        let candidate = base;
        let n = 2;
        while (usedIdx.has(candidate.toLowerCase())) {
          candidate = `${base}_${n}`;
          n += 1;
        }
        usedIdx.add(candidate.toLowerCase());
        idx.name = candidate;
      }
    }
  }

  function emitSQL(model, dialect, includeLayoutMeta = true) {
    const lines = [];
    const enumMap = new Map();
    for (const en of model.enums) {
      enumMap.set(en.name.toLowerCase(), en);
    }
    const enumNames = new Set(enumMap.keys());

    const dialectLabels = {
      postgresql: 'PostgreSQL',
      mysql: 'MySQL',
      sqlserver: 'SQL Server',
      oracle: 'Oracle',
      sqlite: 'SQLite'
    };

    lines.push(`-- Topograph SQL DDL (${dialectLabels[dialect] || dialect})`);
    lines.push('');

    // Enums (native CREATE TYPE for PostgreSQL)
    if (dialect === 'postgresql' && model.enums.length > 0) {
      for (const en of model.enums) {
        const qName = formatQualifiedIdent(en.schema, en.name, dialect);
        const vals = en.values.map((v) => `'${escapeSQLString(v)}'`).join(', ');
        lines.push(`CREATE TYPE ${qName} AS ENUM (${vals});`);
      }
      lines.push('');
    }

    // Tables
    for (const t of model.tables) {
      const qTable = formatQualifiedIdent(t.schema, t.name, dialect);
      const pkCols = t.columns.filter((c) => c.pk);
      const singlePK = pkCols.length === 1;
      const bodyLines = [];

      for (const col of t.columns) {
        const qCol = quoteIdentIfNeeded(col.name, dialect);
        let mappedType = mapTypeForDialect(col.type, dialect, enumNames);
        let enumCheck = '';
        const enumObj = enumMap.get(splitQualifiedName(col.type).name.toLowerCase());
        if (enumObj) {
          if (dialect === 'mysql') {
            mappedType = `ENUM(${enumObj.values.map((v) => `'${escapeSQLString(v)}'`).join(', ')})`;
          } else if (dialect !== 'postgresql') {
            enumCheck = `CHECK (${qCol} IN (${enumObj.values.map((v) => `'${escapeSQLString(v)}'`).join(', ')}))`;
          }
        }

        const parts = [`  ${qCol} ${mappedType}`];

        if (col.increment) {
          if (dialect === 'postgresql') parts.push('GENERATED BY DEFAULT AS IDENTITY');
          else if (dialect === 'mysql') parts.push('AUTO_INCREMENT');
          else if (dialect === 'sqlserver') parts.push('IDENTITY(1,1)');
          else if (dialect === 'oracle') parts.push('GENERATED BY DEFAULT AS IDENTITY');
        }

        if (col.pk && singlePK) {
          parts.push('PRIMARY KEY');
          if (col.increment && dialect === 'sqlite') parts.push('AUTOINCREMENT');
        }

        if (col.notNull && !(col.pk && singlePK)) {
          parts.push('NOT NULL');
        }

        if (col.unique && !(col.pk && singlePK)) {
          parts.push('UNIQUE');
        }

        const mappedDef = mapDefaultForDialect(col.defaultValue, dialect);
        if (mappedDef) {
          parts.push(`DEFAULT ${mappedDef}`);
        }

        if (col.check) {
          parts.push(`CHECK (${col.check})`);
        } else if (enumCheck) {
          parts.push(enumCheck);
        }

        if (dialect === 'mysql' && col.note) {
          parts.push(`COMMENT '${escapeSQLString(col.note)}'`);
        }

        bodyLines.push(parts.join(' '));
      }

      // Composite primary key
      if (pkCols.length > 1) {
        const pkList = pkCols.map((c) => quoteIdentIfNeeded(c.name, dialect)).join(', ');
        bodyLines.push(`  CONSTRAINT ${quoteIdentIfNeeded(`pk_${t.name}`, dialect)} PRIMARY KEY (${pkList})`);
      }

      // Outgoing foreign keys for this table (inline table-level CONSTRAINT keeps SQLite & all dialects valid!)
      const tableRels = model.relations.filter((r) => tableFullKey(r.fromSchema, r.fromTable) === tableFullKey(t.schema, t.name));
      for (const r of tableRels) {
        const fkName = r.name || `fk_${t.name}_${r.toTable}`;
        const fromList = r.fromColumns.map((c) => quoteIdentIfNeeded(c, dialect)).join(', ');
        const toTableQ = formatQualifiedIdent(r.toSchema, r.toTable, dialect);
        const toList = r.toColumns.map((c) => quoteIdentIfNeeded(c, dialect)).join(', ');
        let fkLine = `  CONSTRAINT ${quoteIdentIfNeeded(fkName, dialect)} FOREIGN KEY (${fromList}) REFERENCES ${toTableQ} (${toList})`;
        if (r.onDelete && r.onDelete !== 'NO ACTION') fkLine += ` ON DELETE ${r.onDelete}`;
        if (r.onUpdate && r.onUpdate !== 'NO ACTION' && dialect !== 'oracle') fkLine += ` ON UPDATE ${r.onUpdate}`;
        bodyLines.push(fkLine);
      }

      let trailer = ';';
      if (dialect === 'mysql' && t.note) {
        trailer = ` COMMENT='${escapeSQLString(t.note)}';`;
      }
      lines.push(`CREATE TABLE ${qTable} (`);
      lines.push(bodyLines.join(',\n'));
      lines.push(`)${trailer}`);
      lines.push('');
    }

    // Indexes
    const indexLines = [];
    for (const t of model.tables) {
      const qTable = formatQualifiedIdent(t.schema, t.name, dialect);
      for (const idx of t.indexes) {
        if (!idx.columns || idx.columns.length === 0) continue;
        const uq = idx.unique ? 'UNIQUE ' : '';
        const idxName = quoteIdentIfNeeded(idx.name || `${idx.unique ? 'uq' : 'idx'}_${t.name}_${idx.columns.join('_')}`, dialect);
        const cols = idx.columns.map((c) => quoteIdentIfNeeded(c, dialect)).join(', ');
        const usingClause = (dialect === 'postgresql' && idx.type && idx.type !== 'btree') ? ` USING ${idx.type}` : '';
        const whereClause = idx.where ? ` WHERE ${idx.where}` : '';
        indexLines.push(`CREATE ${uq}INDEX ${idxName} ON ${qTable}${usingClause} (${cols})${whereClause};`);
      }
    }
    if (indexLines.length > 0) {
      lines.push(...indexLines);
      lines.push('');
    }

    // Comments (PostgreSQL / Oracle)
    if (dialect === 'postgresql' || dialect === 'oracle') {
      const commentLines = [];
      for (const t of model.tables) {
        const qTable = formatQualifiedIdent(t.schema, t.name, dialect);
        if (t.note) {
          commentLines.push(`COMMENT ON TABLE ${qTable} IS '${escapeSQLString(t.note)}';`);
        }
        for (const c of t.columns) {
          if (c.note) {
            commentLines.push(`COMMENT ON COLUMN ${qTable}.${quoteIdentIfNeeded(c.name, dialect)} IS '${escapeSQLString(c.note)}';`);
          }
        }
      }
      if (commentLines.length > 0) {
        lines.push(...commentLines);
        lines.push('');
      }
    }

    if (includeLayoutMeta) {
      const meta = buildLayoutMetaObject();
      if (meta) {
        lines.push(`-- @topograph-layout ${JSON.stringify(meta)}`);
      }
    }

    return lines.join('\n').replace(/\n{3,}/g, '\n\n').trim() + '\n';
  }

  function emitDBML(model, includeLayoutMeta = true) {
    const lines = [];
    lines.push('// Topograph DBML Schema');
    lines.push('');

    for (const en of model.enums) {
      const qName = en.schema ? `${en.schema}.${en.name}` : en.name;
      lines.push(`Enum ${qName} {`);
      for (const v of en.values) {
        const safeV = /^[A-Za-z0-9_]+$/.test(v) ? v : `"${v}"`;
        lines.push(`  ${safeV}`);
      }
      lines.push('}');
      lines.push('');
    }

    for (const t of model.tables) {
      const qName = t.schema ? `${t.schema}.${t.name}` : t.name;
      const aliasPart = t.alias ? ` as ${t.alias}` : '';
      const headerSettings = t.color ? ` [headercolor: ${t.color}]` : '';
      lines.push(`Table ${qName}${aliasPart}${headerSettings} {`);
      const pkCols = t.columns.filter((c) => c.pk);
      const singlePK = pkCols.length === 1;

      for (const c of t.columns) {
        const attrs = [];
        if (c.pk && singlePK) attrs.push('pk');
        if (c.notNull && !(c.pk && singlePK)) attrs.push('not null');
        if (c.unique && !(c.pk && singlePK)) attrs.push('unique');
        if (c.increment) attrs.push('increment');
        if (c.defaultValue) {
          const dv = c.defaultValue.trim();
          if (/^'[^']*'$/.test(dv) || /^-?\d+(?:\.\d+)?$/.test(dv) || /^(?:true|false|null)$/i.test(dv)) {
            attrs.push(`default: ${dv}`);
          } else {
            attrs.push(`default: \`${dv}\``);
          }
        }
        if (c.note) {
          attrs.push(`note: '${escapeDBMLString(c.note)}'`);
        }
        const attrStr = attrs.length > 0 ? ` [${attrs.join(', ')}]` : '';
        const typeOut = /\s/.test(c.type) ? `"${c.type}"` : c.type;
        lines.push(`  ${c.name} ${typeOut}${attrStr}`);
      }

      if (pkCols.length > 1 || t.indexes.length > 0) {
        lines.push('');
        lines.push('  indexes {');
        if (pkCols.length > 1) {
          lines.push(`    (${pkCols.map((c) => c.name).join(', ')}) [pk]`);
        }
        for (const idx of t.indexes) {
          const colsExpr = idx.columns.length > 1 ? `(${idx.columns.join(', ')})` : idx.columns[0];
          const ia = [];
          if (idx.unique) ia.push('unique');
          if (idx.name) ia.push(`name: '${escapeDBMLString(idx.name)}'`);
          if (idx.type && idx.type !== 'btree') ia.push(`type: ${idx.type}`);
          lines.push(`    ${colsExpr}${ia.length ? ` [${ia.join(', ')}]` : ''}`);
        }
        lines.push('  }');
      }

      if (t.note) {
        lines.push(`  Note: '${escapeDBMLString(t.note)}'`);
      }

      lines.push('}');
      lines.push('');
    }

    for (const r of model.relations) {
      const fromTbl = r.fromSchema ? `${r.fromSchema}.${r.fromTable}` : r.fromTable;
      const toTbl = r.toSchema ? `${r.toSchema}.${r.toTable}` : r.toTable;
      const fromCols = r.fromColumns.length > 1 ? `(${r.fromColumns.join(', ')})` : r.fromColumns[0];
      const toCols = r.toColumns.length > 1 ? `(${r.toColumns.join(', ')})` : r.toColumns[0];
      const op = r.cardinality === '1:1' ? '-' : (r.cardinality === '1:N' ? '<' : (r.cardinality === 'N:M' ? '<>' : '>'));
      const ra = [];
      if (r.onDelete && r.onDelete !== 'NO ACTION') ra.push(`delete: ${r.onDelete.toLowerCase()}`);
      if (r.onUpdate && r.onUpdate !== 'NO ACTION') ra.push(`update: ${r.onUpdate.toLowerCase()}`);
      const namePart = r.name ? ` ${r.name}` : '';
      lines.push(`Ref${namePart}: ${fromTbl}.${fromCols} ${op} ${toTbl}.${toCols}${ra.length ? ` [${ra.join(', ')}]` : ''}`);
    }

    // Emit TableGroups
    const groupMap = new Map();
    for (const t of model.tables) {
      if (t.group) {
        if (!groupMap.has(t.group)) groupMap.set(t.group, []);
        groupMap.get(t.group).push(t.schema ? `${t.schema}.${t.name}` : t.name);
      }
    }
    if (groupMap.size > 0) {
      lines.push('');
      for (const [gName, tNames] of groupMap.entries()) {
        lines.push(`TableGroup ${gName} {`);
        for (const tn of tNames) lines.push(`  ${tn}`);
        lines.push('}');
        lines.push('');
      }
    }

    if (includeLayoutMeta) {
      const meta = buildLayoutMetaObject();
      if (meta) {
        lines.push('');
        lines.push(`// @topograph-layout ${JSON.stringify(meta)}`);
      }
    }

    return lines.join('\n').replace(/\n{3,}/g, '\n\n').trim() + '\n';
  }

  function emitPlantUMLER(model) {
    // Follows Topograph Design Code ER template (carbon-gray, left to right, ortho, hide circle, Helvetica Neue 13)
    const lines = [
      '@startuml',
      "' === Topograph Parameters ===",
      '!theme carbon-gray',
      'left to right direction',
      'skinparam linetype ortho',
      'hide circle',
      'skinparam packageStyle database',
      '<style>',
      '  element {',
      '    FontName Helvetica Neue',
      '    FontSize 13',
      '  }',
      '</style>',
      "' === End Topograph Parameters ===",
      'title Relational Data Model',
      ''
    ];

    const fkColsByTable = new Map();
    for (const r of model.relations) {
      const key = tableFullKey(r.fromSchema, r.fromTable);
      if (!fkColsByTable.has(key)) fkColsByTable.set(key, new Set());
      for (const c of r.fromColumns) fkColsByTable.get(key).add(c.toLowerCase());
    }

    const aliasMap = new Map();
    model.tables.forEach((t, idx) => {
      const alias = t.name.replace(/[^A-Za-z0-9_]/g, '_') || `t_${idx}`;
      aliasMap.set(tableFullKey(t.schema, t.name), alias);
    });

    for (const t of model.tables) {
      const key = tableFullKey(t.schema, t.name);
      const alias = aliasMap.get(key);
      const disp = tableDisplayName(t);
      const fkSet = fkColsByTable.get(key) || new Set();

      lines.push(`entity "${disp}" as ${alias} {`);
      const pks = t.columns.filter((c) => c.pk);
      const others = t.columns.filter((c) => !c.pk);

      for (const c of pks) {
        const stereo = fkSet.has(c.name.toLowerCase()) ? ' <<PK,FK>>' : ' <<PK>>';
        lines.push(`  * ${c.name} : ${c.type}${stereo}`);
      }
      if (pks.length > 0 && others.length > 0) {
        lines.push('  --');
      }
      for (const c of others) {
        const req = c.notNull ? '* ' : '  ';
        const tags = [];
        if (fkSet.has(c.name.toLowerCase())) tags.push('FK');
        if (c.unique) tags.push('UK');
        const stereo = tags.length > 0 ? ` <<${tags.join(',')}>>` : '';
        lines.push(`  ${req}${c.name} : ${c.type}${stereo}`);
      }
      lines.push('}');
      lines.push('');
    }

    for (const r of model.relations) {
      const fromAlias = aliasMap.get(tableFullKey(r.fromSchema, r.fromTable)) || r.fromTable;
      const toAlias = aliasMap.get(tableFullKey(r.toSchema, r.toTable)) || r.toTable;
      const fromTbl = findTableByRef(r.fromSchema ? `${r.fromSchema}.${r.fromTable}` : r.fromTable);
      const fkCol = fromTbl && fromTbl.columns.find((c) => c.name.toLowerCase() === (r.fromColumns[0] || '').toLowerCase());
      const required = fkCol ? fkCol.notNull : true;

      let connector = required ? '||--o{' : '|o--o{';
      if (r.cardinality === '1:1') connector = required ? '||--||' : '||--o|';
      else if (r.cardinality === 'N:M') connector = '}o--o{';

      const label = r.fromColumns.join(', ');
      lines.push(`${toAlias} ${connector} ${fromAlias} : ${label}`);
    }

    lines.push('');
    lines.push('@enduml');
    return lines.join('\n') + '\n';
  }

  function emitCurrentSource() {
    if (state.syntax === 'dbml') return emitDBML(state.model, true);
    return emitSQL(state.model, state.dialect, true);
  }

  // MARK: - Quick-Entry Shorthand Composer

  function lookupTargetColumnType(targetTableName, targetColName) {
    const t = findTableByRef(targetTableName);
    if (!t) return state.dialect === 'sqlite' ? 'TEXT' : 'uuid';
    const col = t.columns.find((c) => c.name.toLowerCase() === (targetColName || 'id').toLowerCase()) || t.columns.find((c) => c.pk);
    return col ? col.type : (state.dialect === 'sqlite' ? 'TEXT' : 'uuid');
  }

  function parseQuickColumnLine(rawLine, table, modelRef, newTables, newRelations) {
    let line = rawLine.trim();
    if (!line || line.startsWith('--') || line.startsWith('//')) return;

    // Extract note in double or single quotes at end: "..."
    let note = '';
    const noteM = line.match(/\s+"([^"]*)"\s*$/);
    if (noteM) {
      note = noteM[1];
      line = line.slice(0, noteM.index).trim();
    }

    // Check M:N join shorthand:  tags <-> tags.id  OR  <-> tags
    const mnMatch = line.match(/^(?:([A-Za-z_][A-Za-z0-9_]*)\s+)?<->\s*([A-Za-z0-9_.-]+)(?:\.([A-Za-z0-9_]+))?$/);
    if (mnMatch) {
      const targetRef = splitQualifiedName(mnMatch[2]);
      const targetCol = mnMatch[3] || 'id';
      const leftPk = table.columns.find((c) => c.pk) || { name: 'id', type: 'uuid' };
      const rightType = lookupTargetColumnType(targetRef.name, targetCol);
      const joinName = mnMatch[1] && mnMatch[1] !== targetRef.name
        ? mnMatch[1]
        : `${table.name}_${targetRef.name}`;
      const leftFkName = `${singularize(table.name)}_id`;
      const rightFkName = `${singularize(targetRef.name)}_id`;

      const joinTbl = {
        id: makeUniqueId('tbl'),
        schema: table.schema,
        name: joinName,
        alias: '',
        color: autoColorForIndex(modelRef.tables.length + newTables.length + 1),
        note: `Many-to-many join table between ${table.name} and ${targetRef.name}`,
        group: table.group || '',
        collapsed: false,
        line: 1,
        columns: [
          { id: makeUniqueId('col'), name: leftFkName, type: leftPk.type, pk: true, notNull: true, unique: false, increment: false, defaultValue: '', check: '', note: '', line: 1 },
          { id: makeUniqueId('col'), name: rightFkName, type: rightType, pk: true, notNull: true, unique: false, increment: false, defaultValue: '', check: '', note: '', line: 1 }
        ],
        indexes: [
          { id: makeUniqueId('idx'), name: `idx_${joinName}_${rightFkName}`, columns: [rightFkName], unique: false, type: 'btree', where: '', line: 1 }
        ]
      };
      newTables.push(joinTbl);
      newRelations.push(
        {
          id: makeUniqueId('rel'),
          name: `fk_${joinName}_${table.name}`,
          fromSchema: joinTbl.schema, fromTable: joinTbl.name, fromColumns: [leftFkName],
          toSchema: table.schema, toTable: table.name, toColumns: [leftPk.name],
          cardinality: 'N:1', onDelete: 'CASCADE', onUpdate: 'NO ACTION', line: 1
        },
        {
          id: makeUniqueId('rel'),
          name: `fk_${joinName}_${targetRef.name}`,
          fromSchema: joinTbl.schema, fromTable: joinTbl.name, fromColumns: [rightFkName],
          toSchema: targetRef.schema, toTable: targetRef.name, toColumns: [targetCol],
          cardinality: 'N:1', onDelete: 'CASCADE', onUpdate: 'NO ACTION', line: 1
        }
      );
      return;
    }

    // Extract default:  = expr (supports quoted strings or func())
    let defaultValue = '';
    const eqMatch = line.match(/\s+=\s+('(?:''|[^'])*'|[A-Za-z0-9_.]+\([^)]*\)|-?\d+(?:\.\d+)?|true|false|null)/i);
    if (eqMatch) {
      defaultValue = eqMatch[1].trim();
      line = (line.slice(0, eqMatch.index) + ' ' + line.slice(eqMatch.index + eqMatch[0].length)).trim();
    }

    // Extract FK reference: -> target.col  or  1-1 target.col
    let fkTarget = null;
    let isOneToOne = false;
    const fkMatch = line.match(/\s*(->|1-1)\s*([A-Za-z0-9_.-]+?)(?:\.([A-Za-z0-9_]+))?(?=\s|$)/);
    if (fkMatch) {
      isOneToOne = fkMatch[1] === '1-1';
      const tRef = splitQualifiedName(fkMatch[2]);
      fkTarget = { schema: tRef.schema, table: tRef.name, col: fkMatch[3] || 'id' };
      line = (line.slice(0, fkMatch.index) + ' ' + line.slice(fkMatch.index + fkMatch[0].length)).trim();
    }

    // Split remaining tokens respecting parens like varchar(255) or numeric(19,4)
    const tokens = [];
    let buf = '';
    let depth = 0;
    for (let i = 0; i < line.length; i += 1) {
      const ch = line[i];
      if (ch === '(') { depth += 1; buf += ch; }
      else if (ch === ')') { depth = Math.max(0, depth - 1); buf += ch; }
      else if (/\s/.test(ch) && depth === 0) {
        if (buf) { tokens.push(buf); buf = ''; }
      } else {
        buf += ch;
      }
    }
    if (buf) tokens.push(buf);
    if (tokens.length === 0) return;

    const colName = normalizeId(tokens[0]);
    const flagSet = new Set(['pk', 'nn', 'notnull', 'uq', 'unique', 'ai', 'inc', 'increment', 'idx', 'index']);
    let colType = '';
    let pk = false, notNull = false, unique = isOneToOne, increment = false, wantsIdx = false;

    for (let i = 1; i < tokens.length; i += 1) {
      const tok = tokens[i];
      const low = tok.toLowerCase();
      if (low === 'pk') { pk = true; notNull = true; }
      else if (low === 'nn' || low === 'notnull') notNull = true;
      else if (low === 'uq' || low === 'unique') unique = true;
      else if (low === 'ai' || low === 'inc' || low === 'increment') increment = true;
      else if (low === 'idx' || low === 'index') wantsIdx = true;
      else if (!colType && !flagSet.has(low)) {
        colType = tok;
      }
    }

    if (!colType) {
      if (fkTarget) {
        colType = lookupTargetColumnType(fkTarget.table, fkTarget.col);
      } else if (colName === 'id') {
        colType = increment ? 'bigint' : 'uuid';
      } else if (colName.endsWith('_at')) {
        colType = 'timestamptz';
      } else if (colName.startsWith('is_') || colName.startsWith('has_')) {
        colType = 'boolean';
      } else if (colName.endsWith('_minor') || colName.endsWith('_count')) {
        colType = 'bigint';
      } else {
        colType = 'varchar(255)';
      }
    }

    table.columns.push({
      id: makeUniqueId('col'),
      name: colName,
      type: colType,
      pk,
      notNull,
      unique,
      increment,
      defaultValue,
      check: '',
      note,
      line: 1
    });

    if (wantsIdx) {
      table.indexes.push({
        id: makeUniqueId('idx'),
        name: `${unique ? 'uq' : 'idx'}_${table.name}_${colName}`,
        columns: [colName],
        unique,
        type: 'btree',
        where: '',
        line: 1
      });
    }

    if (fkTarget) {
      newRelations.push({
        id: makeUniqueId('rel'),
        name: `fk_${table.name}_${fkTarget.table}`,
        fromSchema: table.schema,
        fromTable: table.name,
        fromColumns: [colName],
        toSchema: fkTarget.schema,
        toTable: fkTarget.table,
        toColumns: [fkTarget.col],
        cardinality: isOneToOne ? '1:1' : 'N:1',
        onDelete: 'NO ACTION',
        onUpdate: 'NO ACTION',
        line: 1
      });
    }
  }

  function parseQuickShorthand(shorthandText) {
    const newTables = [];
    const newRelations = [];
    const rawLines = String(shorthandText || '').replace(/\r\n/g, '\n').split('\n');
    let currentTable = null;

    for (const rawLine of rawLines) {
      const trimmed = rawLine.trim();
      if (!trimmed || trimmed.startsWith('--') || trimmed.startsWith('//')) continue;

      // Single-line compact table:  payments: id uuid pk, order_id -> orders.id nn
      const oneLineMatch = trimmed.match(/^([A-Za-z0-9_.-]+)(?:\s+(#[0-9A-Fa-f]{6}))?\s*:\s*(.+)$/);
      if (oneLineMatch && !rawLine.startsWith(' ') && !rawLine.startsWith('\t')) {
        const { schema, name } = splitQualifiedName(oneLineMatch[1]);
        const tbl = {
          id: makeUniqueId('tbl'),
          schema,
          name,
          alias: '',
          color: oneLineMatch[2] || autoColorForIndex(state.model.tables.length + newTables.length),
          note: '',
          group: '',
          collapsed: false,
          line: 1,
          columns: [],
          indexes: []
        };
        const cols = splitTopLevelCommas(oneLineMatch[3], 1);
        for (const c of cols) {
          parseQuickColumnLine(c.text, tbl, state.model, newTables, newRelations);
        }
        newTables.push(tbl);
        currentTable = tbl;
        continue;
      }

      // Indented column line belonging to currentTable
      if ((rawLine.startsWith(' ') || rawLine.startsWith('\t')) && currentTable) {
        parseQuickColumnLine(trimmed, currentTable, state.model, newTables, newRelations);
        continue;
      }

      // Table header line:  invoices [#color] ["note"]
      const hdrMatch = trimmed.match(/^([A-Za-z0-9_.-]+)(?:\s+(#[0-9A-Fa-f]{6}))?(?:\s+"([^"]*)")?$/);
      if (hdrMatch) {
        const { schema, name } = splitQualifiedName(hdrMatch[1]);
        currentTable = {
          id: makeUniqueId('tbl'),
          schema,
          name,
          alias: '',
          color: hdrMatch[2] || autoColorForIndex(state.model.tables.length + newTables.length),
          note: hdrMatch[3] || '',
          group: '',
          collapsed: false,
          line: 1,
          columns: [],
          indexes: []
        };
        newTables.push(currentTable);
      } else if (currentTable) {
        // Fallback: treat as column line on currentTable
        parseQuickColumnLine(trimmed, currentTable, state.model, newTables, newRelations);
      }
    }

    return { tables: newTables, relations: newRelations };
  }

  // MARK: - Auto-Layout (Layered Topological Layout)

  const CARD_MIN_W = 232;
  const CARD_MAX_W = 360;
  const CARD_HEADER_H = 34;
  const CARD_ROW_H = 26;
  const CARD_IDX_ROW_H = 21;
  const CARD_FOOTER_H = 24;

  function computeTableCardDimensions(t) {
    let maxNameW = measureTextWidth(tableDisplayName(t), '600 13px -apple-system, sans-serif') + 56;
    for (const c of t.columns) {
      const badgeW = (c.pk || c.unique || c.notNull) ? 46 : 24;
      const colW = measureTextWidth(c.name, '500 12px ui-monospace, SFMono-Regular, Menlo, monospace');
      const typeW = state.viewOptions.showTypes
        ? measureTextWidth(c.type, '11px ui-monospace, SFMono-Regular, Menlo, monospace') + 18
        : 0;
      maxNameW = Math.max(maxNameW, badgeW + colW + typeW + 30);
    }
    const width = Math.round(Math.max(CARD_MIN_W, Math.min(CARD_MAX_W, maxNameW)));
    if (t.collapsed) {
      return { width, height: CARD_HEADER_H + 8 };
    }
    const colsH = Math.max(1, t.columns.length) * CARD_ROW_H;
    const idxH = (state.viewOptions.showIndexes && t.indexes.length > 0)
      ? 18 + t.indexes.length * CARD_IDX_ROW_H
      : 0;
    const height = CARD_HEADER_H + colsH + idxH + CARD_FOOTER_H;
    return { width, height };
  }

  function computeEnumCardDimensions(en) {
    let maxW = measureTextWidth(en.name, '600 12.5px -apple-system, sans-serif') + 68;
    for (const v of en.values) {
      maxW = Math.max(maxW, measureTextWidth(v, '11.5px ui-monospace, SFMono-Regular, Menlo, monospace') + 36);
    }
    const width = Math.round(Math.max(176, Math.min(280, maxW)));
    const height = 32 + Math.max(1, en.values.length) * 22 + 10;
    return { width, height };
  }

  function runAutoLayout(forceAll = true) {
    const tables = state.model.tables;
    if (tables.length === 0 && state.model.enums.length === 0) return;

    // Build parent -> child adjacency (parent = referenced target, child = FK holder)
    const keys = tables.map((t) => tableFullKey(t.schema, t.name));
    const keySet = new Set(keys);
    const parentsOf = new Map(keys.map((k) => [k, new Set()]));
    const childrenOf = new Map(keys.map((k) => [k, new Set()]));

    for (const r of state.model.relations) {
      const fk = tableFullKey(r.fromSchema, r.fromTable);
      const tk = tableFullKey(r.toSchema, r.toTable);
      if (keySet.has(fk) && keySet.has(tk) && fk !== tk) {
        parentsOf.get(fk).add(tk);
        childrenOf.get(tk).add(fk);
      }
    }

    // Compute topological rank (parents left -> children right)
    const rankMap = new Map();
    const visiting = new Set();
    function computeRank(k) {
      if (rankMap.has(k)) return rankMap.get(k);
      if (visiting.has(k)) return 0;
      visiting.add(k);
      let maxParentRank = -1;
      for (const p of parentsOf.get(k) || []) {
        maxParentRank = Math.max(maxParentRank, computeRank(p));
      }
      visiting.delete(k);
      const rank = maxParentRank + 1;
      rankMap.set(k, rank);
      return rank;
    }

    for (const k of keys) computeRank(k);

    // Group connected tables by rank; isolated tables placed cleanly in a bottom/right grid
    const connectedByRank = new Map();
    const isolated = [];
    for (const t of tables) {
      const k = tableFullKey(t.schema, t.name);
      const deg = (parentsOf.get(k)?.size || 0) + (childrenOf.get(k)?.size || 0);
      if (deg === 0 && tables.length > 3) {
        isolated.push(t);
      } else {
        const r = rankMap.get(k) || 0;
        if (!connectedByRank.has(r)) connectedByRank.set(r, []);
        connectedByRank.get(r).push(t);
      }
    }

    const sortedRanks = [...connectedByRank.keys()].sort((a, b) => a - b);
    const colGapX = 96;
    const rowGapY = 44;
    let curX = 60;
    let maxUsedY = 60;

    for (const r of sortedRanks) {
      const bucket = connectedByRank.get(r);
      // Sort by group name then table name to keep groups clustered
      bucket.sort((a, b) => (a.group || '').localeCompare(b.group || '') || a.name.localeCompare(b.name));
      let curY = 70;
      let colMaxW = CARD_MIN_W;
      for (const t of bucket) {
        const dims = computeTableCardDimensions(t);
        colMaxW = Math.max(colMaxW, dims.width);
        if (forceAll || !Number.isFinite(t.x) || !Number.isFinite(t.y)) {
          t.x = Math.round(curX / 10) * 10;
          t.y = Math.round(curY / 10) * 10;
        }
        curY += dims.height + rowGapY;
      }
      maxUsedY = Math.max(maxUsedY, curY);
      curX += colMaxW + colGapX;
    }

    // Place isolated tables in rows below
    if (isolated.length > 0) {
      let ix = 60;
      let iy = maxUsedY + 24;
      let rowH = 0;
      const perRow = Math.max(3, Math.ceil(Math.sqrt(isolated.length)));
      isolated.forEach((t, idx) => {
        const dims = computeTableCardDimensions(t);
        if (idx > 0 && idx % perRow === 0) {
          ix = 60;
          iy += rowH + rowGapY;
          rowH = 0;
        }
        if (forceAll || !Number.isFinite(t.x) || !Number.isFinite(t.y)) {
          t.x = Math.round(ix / 10) * 10;
          t.y = Math.round(iy / 10) * 10;
        }
        ix += dims.width + 64;
        rowH = Math.max(rowH, dims.height);
      });
      maxUsedY = Math.max(maxUsedY, iy + rowH + 40);
    }

    // Place enums neatly in a side column on the far right (or left if no tables)
    if (state.model.enums.length > 0) {
      let ex = Math.max(60, curX);
      let ey = 70;
      for (const en of state.model.enums) {
        const dims = computeEnumCardDimensions(en);
        if (forceAll || !Number.isFinite(en.x) || !Number.isFinite(en.y)) {
          en.x = Math.round(ex / 10) * 10;
          en.y = Math.round(ey / 10) * 10;
        }
        ey += dims.height + 28;
      }
    }
  }

  // MARK: - SVG Canvas Rendering

  function themePalette() {
    const dark = state.backdrop === 'dark';
    return dark ? {
      dark: true,
      cardBg: '#161f30',
      cardBorder: '#334155',
      cardBorderSelected: '#22d3ee',
      rowHover: '#1e293b',
      rowAlt: '#1a2538',
      divider: '#25334a',
      textPrimary: '#f1f5f9',
      textSecondary: '#94a3b8',
      textType: '#7dd3fc',
      pkBg: 'rgba(251, 191, 36, 0.18)',
      pkText: '#fbbf24',
      fkBg: 'rgba(56, 189, 248, 0.18)',
      fkText: '#38bdf8',
      uqBg: 'rgba(167, 139, 250, 0.18)',
      uqText: '#c4b5fd',
      nnDot: '#f59e0b',
      relStroke: '#64748b',
      relHighlight: '#22d3ee',
      relSelected: '#38bdf8',
      groupBg: 'rgba(34, 211, 238, 0.05)',
      groupBorder: 'rgba(148, 163, 184, 0.35)',
      enumBg: '#1b1d36',
      enumHeader: '#6d28d9',
      enumBorder: '#4c1d95',
      portFill: '#22d3ee',
      shadowFilter: 'url(#erd-card-shadow-dark)'
    } : {
      dark: false,
      cardBg: '#ffffff',
      cardBorder: '#cbd5e1',
      cardBorderSelected: '#0284c7',
      rowHover: '#f1f5f9',
      rowAlt: '#f8fafc',
      divider: '#e2e8f0',
      textPrimary: '#0f172a',
      textSecondary: '#64748b',
      textType: '#0369a1',
      pkBg: '#fef3c7',
      pkText: '#b45309',
      fkBg: '#e0f2fe',
      fkText: '#0369a1',
      uqBg: '#ede9fe',
      uqText: '#6d28d9',
      nnDot: '#d97706',
      relStroke: '#64748b',
      relHighlight: '#0284c7',
      relSelected: '#2563eb',
      groupBg: 'rgba(2, 132, 199, 0.045)',
      groupBorder: 'rgba(100, 116, 139, 0.40)',
      enumBg: '#faf5ff',
      enumHeader: '#7c3aed',
      enumBorder: '#ddd6fe',
      portFill: '#0284c7',
      shadowFilter: 'url(#erd-card-shadow)'
    };
  }

  function svgElCreate(tag, attrs = {}) {
    const el = document.createElementNS(SVG_NS, tag);
    for (const [k, v] of Object.entries(attrs)) {
      if (v !== undefined && v !== null) el.setAttribute(k, String(v));
    }
    return el;
  }

  function applyViewportTransform() {
    viewportEl.setAttribute('transform', `translate(${state.panX}, ${state.panY}) scale(${state.scale})`);
  }

  function computeContentBounds() {
    let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
    for (const g of state.cardGeometry.values()) {
      minX = Math.min(minX, g.x);
      minY = Math.min(minY, g.y);
      maxX = Math.max(maxX, g.x + g.width);
      maxY = Math.max(maxY, g.y + g.height);
    }
    if (state.viewOptions.showEnums) {
      for (const g of state.enumGeometry.values()) {
        minX = Math.min(minX, g.x);
        minY = Math.min(minY, g.y);
        maxX = Math.max(maxX, g.x + g.width);
        maxY = Math.max(maxY, g.y + g.height);
      }
    }
    if (!Number.isFinite(minX)) {
      return { minX: 0, minY: 0, width: 640, height: 420 };
    }
    return {
      minX,
      minY,
      width: Math.max(120, maxX - minX),
      height: Math.max(120, maxY - minY)
    };
  }

  function drawCrowsFootEndpoint(parent, x, y, dirX, kind, strokeColor, bgColor) {
    // dirX = +1 means line goes rightward from anchor (left edge of box -> symbol extends leftward from x)
    // dirX = -1 means line goes leftward from anchor (right edge of box -> symbol extends rightward from x)
    // Wait: anchor (x, y) is right at box edge; stem goes outward in direction `outDir` (+1 = right edge, -1 = left edge)
    const out = dirX; // +1 for right side of table, -1 for left side of table
    const g = svgElCreate('g', { 'pointer-events': 'none' });

    if (kind === 'many' || kind === 'zero-many') {
      // Crow's foot 3 prongs attaching to box edge x from stem at x + out*13
      const stemX = x + out * 13;
      g.appendChild(svgElCreate('path', {
        d: `M ${stemX} ${y} L ${x} ${y - 6} M ${stemX} ${y} L ${x} ${y} M ${stemX} ${y} L ${x} ${y + 6}`,
        fill: 'none',
        stroke: strokeColor,
        'stroke-width': 1.6,
        'stroke-linecap': 'round'
      }));
      if (kind === 'zero-many') {
        g.appendChild(svgElCreate('circle', {
          cx: x + out * 17,
          cy: y,
          r: 3.4,
          fill: bgColor,
          stroke: strokeColor,
          'stroke-width': 1.5
        }));
      } else {
        const barX = x + out * 15;
        g.appendChild(svgElCreate('line', {
          x1: barX, y1: y - 5.5, x2: barX, y2: y + 5.5,
          stroke: strokeColor, 'stroke-width': 1.6, 'stroke-linecap': 'round'
        }));
      }
    } else if (kind === 'one' || kind === 'zero-one') {
      const bar1 = x + out * 7;
      g.appendChild(svgElCreate('line', {
        x1: bar1, y1: y - 5.5, x2: bar1, y2: y + 5.5,
        stroke: strokeColor, 'stroke-width': 1.6, 'stroke-linecap': 'round'
      }));
      if (kind === 'zero-one') {
        g.appendChild(svgElCreate('circle', {
          cx: x + out * 14,
          cy: y,
          r: 3.4,
          fill: bgColor,
          stroke: strokeColor,
          'stroke-width': 1.5
        }));
      } else {
        const bar2 = x + out * 12;
        g.appendChild(svgElCreate('line', {
          x1: bar2, y1: y - 5.5, x2: bar2, y2: y + 5.5,
          stroke: strokeColor, 'stroke-width': 1.6, 'stroke-linecap': 'round'
        }));
      }
    }
    parent.appendChild(g);
  }

  function renderAll() {
    const pal = themePalette();
    groupsLayer.innerHTML = '';
    relationsLayer.innerHTML = '';
    tablesLayer.innerHTML = '';
    state.cardGeometry.clear();
    state.enumGeometry.clear();

    // Map FK columns per table for quick badge rendering
    const fkColMap = new Map();
    for (const r of state.model.relations) {
      const k = tableFullKey(r.fromSchema, r.fromTable);
      if (!fkColMap.has(k)) fkColMap.set(k, new Set());
      for (const c of r.fromColumns) fkColMap.get(k).add(c.toLowerCase());
    }

    // Determine active highlight context
    const focusTableKey = state.hoveredTableId
      || (state.selectedType === 'table' ? state.selectedId : '');
    const connectedTableKeys = new Set();
    const connectedRelIds = new Set();
    if (focusTableKey) {
      connectedTableKeys.add(focusTableKey);
      for (const r of state.model.relations) {
        const fk = tableFullKey(r.fromSchema, r.fromTable);
        const tk = tableFullKey(r.toSchema, r.toTable);
        if (fk === focusTableKey || tk === focusTableKey) {
          connectedTableKeys.add(fk);
          connectedTableKeys.add(tk);
          connectedRelIds.add(r.id);
        }
      }
    } else if (state.hoveredRelId || state.selectedType === 'relation') {
      const rid = state.hoveredRelId || state.selectedId;
      const r = state.model.relations.find((x) => x.id === rid);
      if (r) {
        connectedRelIds.add(r.id);
        connectedTableKeys.add(tableFullKey(r.fromSchema, r.fromTable));
        connectedTableKeys.add(tableFullKey(r.toSchema, r.toTable));
      }
    }

    // 1. Pre-compute table card geometries
    for (const t of state.model.tables) {
      const key = tableFullKey(t.schema, t.name);
      const dims = computeTableCardDimensions(t);
      const colYMap = new Map();
      t.columns.forEach((c, idx) => {
        const cy = t.collapsed
          ? t.y + CARD_HEADER_H / 2
          : t.y + CARD_HEADER_H + idx * CARD_ROW_H + CARD_ROW_H / 2;
        colYMap.set(c.name.toLowerCase(), cy);
      });
      state.cardGeometry.set(key, {
        table: t,
        x: t.x,
        y: t.y,
        width: dims.width,
        height: dims.height,
        colYMap
      });
    }

    // 2. Render TableGroup / Schema frames
    const groupBuckets = new Map();
    for (const t of state.model.tables) {
      const gName = t.group || '';
      if (!gName) continue;
      if (!groupBuckets.has(gName)) groupBuckets.set(gName, []);
      groupBuckets.get(gName).push(tableFullKey(t.schema, t.name));
    }
    for (const [gName, tKeys] of groupBuckets.entries()) {
      let minX = Infinity, minY = Infinity, maxX = -Infinity, maxY = -Infinity;
      for (const tk of tKeys) {
        const g = state.cardGeometry.get(tk);
        if (!g) continue;
        minX = Math.min(minX, g.x);
        minY = Math.min(minY, g.y);
        maxX = Math.max(maxX, g.x + g.width);
        maxY = Math.max(maxY, g.y + g.height);
      }
      if (!Number.isFinite(minX)) continue;
      const pad = 20;
      const topPad = 34;
      const grp = svgElCreate('g');
      grp.appendChild(svgElCreate('rect', {
        x: minX - pad,
        y: minY - topPad,
        width: (maxX - minX) + pad * 2,
        height: (maxY - minY) + topPad + pad,
        rx: 12,
        fill: pal.groupBg,
        stroke: pal.groupBorder,
        'stroke-width': 1.4,
        'stroke-dasharray': '6 4'
      }));
      const gLabel = svgElCreate('text', {
        x: minX - pad + 12,
        y: minY - topPad + 20,
        fill: pal.textSecondary,
        'font-family': '-apple-system, BlinkMacSystemFont, sans-serif',
        'font-size': 11,
        'font-weight': 700
      });
      gLabel.textContent = gName.replace(/_/g, ' ');
      grp.appendChild(gLabel);
      groupsLayer.appendChild(grp);
    }

    // 3. Render Relationships (Crow's-Foot Connectors)
    const pairChannelCounter = new Map();
    for (const r of state.model.relations) {
      const fromKey = tableFullKey(r.fromSchema, r.fromTable);
      const toKey = tableFullKey(r.toSchema, r.toTable);
      const fromGeom = state.cardGeometry.get(fromKey);
      const toGeom = state.cardGeometry.get(toKey);
      if (!fromGeom || !toGeom) continue;

      const fromColName = (r.fromColumns[0] || '').toLowerCase();
      const toColName = (r.toColumns[0] || '').toLowerCase();
      const y1 = fromGeom.colYMap.get(fromColName) ?? (fromGeom.y + CARD_HEADER_H / 2);
      const y2 = toGeom.colYMap.get(toColName) ?? (toGeom.y + CARD_HEADER_H / 2);

      // Determine anchor sides
      const selfRef = fromKey === toKey;
      let x1, x2, out1, out2;
      if (selfRef) {
        x1 = fromGeom.x + fromGeom.width;
        x2 = toGeom.x + toGeom.width;
        out1 = 1;
        out2 = 1;
      } else {
        const fromCenter = fromGeom.x + fromGeom.width / 2;
        const toCenter = toGeom.x + toGeom.width / 2;
        if (fromCenter < toCenter - 40) {
          x1 = fromGeom.x + fromGeom.width; out1 = 1;
          x2 = toGeom.x; out2 = -1;
        } else if (toCenter < fromCenter - 40) {
          x1 = fromGeom.x; out1 = -1;
          x2 = toGeom.x + toGeom.width; out2 = 1;
        } else {
          // Stacked vertically: connect via right sides cleanly
          x1 = fromGeom.x + fromGeom.width; out1 = 1;
          x2 = toGeom.x + toGeom.width; out2 = 1;
        }
      }

      const pairId = [fromKey, toKey].sort().join('::');
      const chIdx = pairChannelCounter.get(pairId) || 0;
      pairChannelCounter.set(pairId, chIdx + 1);
      const channelOffset = (chIdx % 2 === 0 ? 1 : -1) * Math.ceil(chIdx / 2) * 14;

      const stub = 24;
      const sx1 = x1 + out1 * stub;
      const sx2 = x2 + out2 * stub;
      let pathD = '';

      if (selfRef) {
        const loopX = x1 + 44 + chIdx * 16;
        const ly2 = Math.abs(y2 - y1) < 12 ? y1 - 24 : y2;
        pathD = `M ${x1} ${y1} L ${loopX} ${y1} L ${loopX} ${ly2} L ${x2} ${ly2}`;
      } else if (state.viewOptions.routing === 'curved') {
        const dx = Math.max(48, Math.abs(sx2 - sx1) * 0.45);
        pathD = `M ${x1} ${y1} L ${sx1} ${y1} C ${sx1 + out1 * dx} ${y1}, ${sx2 + out2 * dx} ${y2}, ${sx2} ${y2} L ${x2} ${y2}`;
      } else {
        // Clean orthogonal elbow routing
        if ((out1 === 1 && out2 === -1 && sx1 <= sx2) || (out1 === -1 && out2 === 1 && sx1 >= sx2)) {
          const midX = (sx1 + sx2) / 2 + channelOffset;
          pathD = `M ${x1} ${y1} L ${midX} ${y1} L ${midX} ${y2} L ${x2} ${y2}`;
        } else {
          const outerX = out1 === 1
            ? Math.max(sx1, sx2) + 18 + Math.abs(channelOffset)
            : Math.min(sx1, sx2) - 18 - Math.abs(channelOffset);
          pathD = `M ${x1} ${y1} L ${outerX} ${y1} L ${outerX} ${y2} L ${x2} ${y2}`;
        }
      }

      const isSelected = state.selectedType === 'relation' && state.selectedId === r.id;
      const isHighlighted = connectedRelIds.has(r.id);
      const isDimmed = (focusTableKey || state.hoveredRelId) && !isHighlighted && !isSelected;

      const strokeColor = isSelected ? pal.relSelected : (isHighlighted ? pal.relHighlight : pal.relStroke);
      const strokeW = isSelected ? 2.4 : (isHighlighted ? 2.1 : 1.5);
      const opacity = isDimmed ? 0.24 : 1;

      const relGroup = svgElCreate('g', {
        'data-rel-id': r.id,
        opacity
      });

      // Invisible wide hit path for effortless clicking/hovering
      const hitPath = svgElCreate('path', {
        d: pathD,
        fill: 'none',
        stroke: 'transparent',
        'stroke-width': 14,
        class: 'erd-rel-hit',
        'data-rel-id': r.id
      });
      relGroup.appendChild(hitPath);

      relGroup.appendChild(svgElCreate('path', {
        d: pathD,
        fill: 'none',
        stroke: strokeColor,
        'stroke-width': strokeW,
        'stroke-linejoin': 'round',
        'stroke-linecap': 'round',
        'pointer-events': 'none'
      }));

      // Crow's-foot cardinality symbols
      const fromColObj = fromGeom.table.columns.find((c) => c.name.toLowerCase() === fromColName);
      const fromRequired = fromColObj ? fromColObj.notNull : true;
      let fromKind = 'zero-many';
      let toKind = fromRequired ? 'one' : 'zero-one';
      if (r.cardinality === '1:1') {
        fromKind = fromRequired ? 'one' : 'zero-one';
        toKind = 'one';
      } else if (r.cardinality === '1:N') {
        fromKind = 'one';
        toKind = 'zero-many';
      } else if (r.cardinality === 'N:M') {
        fromKind = 'zero-many';
        toKind = 'zero-many';
      }
      drawCrowsFootEndpoint(relGroup, x1, y1, out1, fromKind, strokeColor, pal.cardBg);
      drawCrowsFootEndpoint(relGroup, x2, y2, out2, toKind, strokeColor, pal.cardBg);

      relationsLayer.appendChild(relGroup);
    }

    // 4. Render Table Cards
    for (const t of state.model.tables) {
      const key = tableFullKey(t.schema, t.name);
      const geom = state.cardGeometry.get(key);
      if (!geom) continue;
      const isSelected = state.selectedType === 'table' && state.selectedId === key;
      const isDimmed = (focusTableKey || state.hoveredRelId) && !connectedTableKeys.has(key) && !isSelected;
      const fkSet = fkColMap.get(key) || new Set();
      const headerColor = t.color || '#2563EB';

      const cardG = svgElCreate('g', {
        class: 'erd-table-card' + (isSelected ? ' selected' : ''),
        'data-table-key': key,
        transform: `translate(${geom.x}, ${geom.y})`,
        opacity: isDimmed ? 0.42 : 1
      });

      // Outer card box with shadow
      cardG.appendChild(svgElCreate('rect', {
        x: 0,
        y: 0,
        width: geom.width,
        height: geom.height,
        rx: 8,
        fill: pal.cardBg,
        stroke: isSelected ? pal.cardBorderSelected : pal.cardBorder,
        'stroke-width': isSelected ? 2 : 1.2,
        filter: pal.shadowFilter
      }));

      // Colored top header bar (rounded top corners)
      const hdrPath = `M 8 0 H ${geom.width - 8} Q ${geom.width} 0 ${geom.width} 8 V ${CARD_HEADER_H} H 0 V 8 Q 0 0 8 0 Z`;
      cardG.appendChild(svgElCreate('path', {
        d: hdrPath,
        fill: headerColor,
        'data-table-header': key
      }));

      // Table title text
      const titleText = svgElCreate('text', {
        x: 11,
        y: 22,
        fill: '#ffffff',
        'font-family': '-apple-system, BlinkMacSystemFont, "SF Pro Text", sans-serif',
        'font-size': 12.5,
        'font-weight': 700,
        'pointer-events': 'none'
      });
      titleText.textContent = tableDisplayName(t);
      cardG.appendChild(titleText);

      // Header quick collapse button & add-col button
      const addColBtn = svgElCreate('g', {
        class: 'erd-add-col-btn',
        'data-action': 'quick-add-col',
        'data-table-key': key
      });
      addColBtn.appendChild(svgElCreate('rect', {
        x: geom.width - 28,
        y: 7,
        width: 20,
        height: 20,
        rx: 4,
        fill: 'rgba(255,255,255,0.18)'
      }));
      const plusTxt = svgElCreate('text', {
        x: geom.width - 18,
        y: 21,
        fill: '#ffffff',
        'text-anchor': 'middle',
        'font-size': 14,
        'font-weight': 700,
        'pointer-events': 'none'
      });
      plusTxt.textContent = '+';
      addColBtn.appendChild(plusTxt);
      cardG.appendChild(addColBtn);

      if (!t.collapsed) {
        // Render Column Rows
        t.columns.forEach((col, cIdx) => {
          const ry = CARD_HEADER_H + cIdx * CARD_ROW_H;
          const isFK = fkSet.has(col.name.toLowerCase());

          const rowG = svgElCreate('g', {
            class: 'erd-col-row',
            'data-table-key': key,
            'data-col-index': cIdx,
            'data-col-name': col.name
          });

          // Alternating subtle zebra row background
          rowG.appendChild(svgElCreate('rect', {
            x: 1,
            y: ry,
            width: geom.width - 2,
            height: CARD_ROW_H,
            fill: cIdx % 2 === 1 ? pal.rowAlt : pal.cardBg
          }));

          // Row hairline separator
          if (cIdx > 0) {
            rowG.appendChild(svgElCreate('line', {
              x1: 1, y1: ry, x2: geom.width - 1, y2: ry,
              stroke: pal.divider, 'stroke-width': 0.8
            }));
          }

          let textX = 11;

          // Constraint badge pill (PK / FK / UQ)
          if (state.viewOptions.showConstraints) {
            if (col.pk) {
              rowG.appendChild(svgElCreate('rect', {
                x: textX, y: ry + 5, width: 22, height: 15, rx: 3, fill: pal.pkBg
              }));
              const pkT = svgElCreate('text', {
                x: textX + 11, y: ry + 15.5, fill: pal.pkText, 'text-anchor': 'middle',
                'font-family': 'ui-monospace, SFMono-Regular, Menlo, monospace',
                'font-size': 9, 'font-weight': 700, 'pointer-events': 'none'
              });
              pkT.textContent = 'PK';
              rowG.appendChild(pkT);
              textX += 26;
            }
            if (isFK) {
              rowG.appendChild(svgElCreate('rect', {
                x: textX, y: ry + 5, width: 22, height: 15, rx: 3, fill: pal.fkBg
              }));
              const fkT = svgElCreate('text', {
                x: textX + 11, y: ry + 15.5, fill: pal.fkText, 'text-anchor': 'middle',
                'font-family': 'ui-monospace, SFMono-Regular, Menlo, monospace',
                'font-size': 9, 'font-weight': 700, 'pointer-events': 'none'
              });
              fkT.textContent = 'FK';
              rowG.appendChild(fkT);
              textX += 26;
            } else if (col.unique && !col.pk) {
              rowG.appendChild(svgElCreate('rect', {
                x: textX, y: ry + 5, width: 22, height: 15, rx: 3, fill: pal.uqBg
              }));
              const uqT = svgElCreate('text', {
                x: textX + 11, y: ry + 15.5, fill: pal.uqText, 'text-anchor': 'middle',
                'font-family': 'ui-monospace, SFMono-Regular, Menlo, monospace',
                'font-size': 9, 'font-weight': 700, 'pointer-events': 'none'
              });
              uqT.textContent = 'UQ';
              rowG.appendChild(uqT);
              textX += 26;
            }
            if (!col.pk && !isFK && !col.unique && col.notNull) {
              rowG.appendChild(svgElCreate('circle', {
                cx: textX + 5, cy: ry + 13, r: 2.6, fill: pal.nnDot
              }));
              textX += 14;
            }
          }

          // Column Name
          const nameTxt = svgElCreate('text', {
            x: textX,
            y: ry + 16.5,
            fill: col.pk ? pal.textPrimary : (isFK ? pal.fkText : pal.textPrimary),
            'font-family': 'ui-monospace, SFMono-Regular, Menlo, monospace',
            'font-size': 11.5,
            'font-weight': col.pk ? 700 : 500,
            'pointer-events': 'none'
          });
          nameTxt.textContent = col.name + (col.notNull && !col.pk && state.viewOptions.showConstraints ? '' : (!col.notNull ? '?' : ''));
          rowG.appendChild(nameTxt);

          // Data type right-aligned
          if (state.viewOptions.showTypes) {
            const typeTxt = svgElCreate('text', {
              x: geom.width - (col.note ? 20 : 11),
              y: ry + 16.5,
              fill: pal.textType,
              'text-anchor': 'end',
              'font-family': 'ui-monospace, SFMono-Regular, Menlo, monospace',
              'font-size': 10.5,
              'pointer-events': 'none'
            });
            typeTxt.textContent = col.type;
            rowG.appendChild(typeTxt);
          }

          // Subtle note dot indicator
          if (col.note) {
            rowG.appendChild(svgElCreate('circle', {
              cx: geom.width - 10,
              cy: ry + 13,
              r: 2.8,
              fill: '#f59e0b',
              'pointer-events': 'none'
            }));
          }

          // Left & Right FK drag ports
          rowG.appendChild(svgElCreate('circle', {
            class: 'erd-port',
            cx: 0,
            cy: ry + CARD_ROW_H / 2,
            r: 4.8,
            fill: pal.portFill,
            stroke: '#ffffff',
            'stroke-width': 1.4,
            'data-port-table': key,
            'data-port-col': col.name
          }));
          rowG.appendChild(svgElCreate('circle', {
            class: 'erd-port',
            cx: geom.width,
            cy: ry + CARD_ROW_H / 2,
            r: 4.8,
            fill: pal.portFill,
            stroke: '#ffffff',
            'stroke-width': 1.4,
            'data-port-table': key,
            'data-port-col': col.name
          }));

          cardG.appendChild(rowG);
        });

        // Indexes Band (if enabled and present)
        let curY = CARD_HEADER_H + Math.max(1, t.columns.length) * CARD_ROW_H;
        if (state.viewOptions.showIndexes && t.indexes.length > 0) {
          cardG.appendChild(svgElCreate('line', {
            x1: 1, y1: curY, x2: geom.width - 1, y2: curY,
            stroke: pal.cardBorder, 'stroke-width': 1
          }));
          const idxHdr = svgElCreate('text', {
            x: 10, y: curY + 13, fill: pal.textSecondary,
            'font-family': '-apple-system, sans-serif',
            'font-size': 9.5, 'font-weight': 700, 'pointer-events': 'none'
          });
          idxHdr.textContent = `INDEXES (${t.indexes.length})`;
          cardG.appendChild(idxHdr);
          curY += 18;
          for (const idx of t.indexes) {
            const idxT = svgElCreate('text', {
              x: 10, y: curY + 13, fill: pal.textSecondary,
              'font-family': 'ui-monospace, SFMono-Regular, Menlo, monospace',
              'font-size': 10, 'pointer-events': 'none'
            });
            const badge = idx.unique ? 'UQ ' : 'IX ';
            idxT.textContent = `${badge}(${idx.columns.join(', ')})`;
            cardG.appendChild(idxT);
            curY += CARD_IDX_ROW_H;
          }
        }

        // Subtle Footer Action Bar (+ Add Column)
        cardG.appendChild(svgElCreate('line', {
          x1: 1, y1: curY, x2: geom.width - 1, y2: curY,
          stroke: pal.divider, 'stroke-width': 0.8
        }));
        const footerBtn = svgElCreate('g', {
          class: 'erd-add-col-btn',
          'data-action': 'quick-add-col',
          'data-table-key': key
        });
        footerBtn.appendChild(svgElCreate('rect', {
          x: 2, y: curY + 1, width: geom.width - 4, height: CARD_FOOTER_H - 3, rx: 5, fill: 'transparent'
        }));
        const footT = svgElCreate('text', {
          x: geom.width / 2,
          y: curY + 15.5,
          fill: pal.textSecondary,
          'text-anchor': 'middle',
          'font-family': '-apple-system, sans-serif',
          'font-size': 10.5,
          'font-weight': 500,
          'pointer-events': 'none'
        });
        footT.textContent = '+ Add column';
        footerBtn.appendChild(footT);
        cardG.appendChild(footerBtn);
      }

      tablesLayer.appendChild(cardG);
    }

    // 5. Render Enum Cards
    if (state.viewOptions.showEnums) {
      for (const en of state.model.enums) {
        const key = tableFullKey(en.schema, en.name);
        const dims = computeEnumCardDimensions(en);
        const ex = Number.isFinite(en.x) ? en.x : 60;
        const ey = Number.isFinite(en.y) ? en.y : 60;
        state.enumGeometry.set(key, { enumObj: en, x: ex, y: ey, width: dims.width, height: dims.height });

        const isSelected = state.selectedType === 'enum' && state.selectedId === key;
        const g = svgElCreate('g', {
          class: 'erd-table-card',
          'data-enum-key': key,
          transform: `translate(${ex}, ${ey})`
        });
        g.appendChild(svgElCreate('rect', {
          x: 0, y: 0, width: dims.width, height: dims.height, rx: 8,
          fill: pal.enumBg,
          stroke: isSelected ? pal.cardBorderSelected : pal.enumBorder,
          'stroke-width': isSelected ? 2 : 1.2,
          filter: pal.shadowFilter
        }));
        const eHdrPath = `M 8 0 H ${dims.width - 8} Q ${dims.width} 0 ${dims.width} 8 V 30 H 0 V 8 Q 0 0 8 0 Z`;
        g.appendChild(svgElCreate('path', { d: eHdrPath, fill: pal.enumHeader }));
        const eTitle = svgElCreate('text', {
          x: 10, y: 19.5, fill: '#ffffff',
          'font-family': '-apple-system, sans-serif',
          'font-size': 11.5, 'font-weight': 700, 'pointer-events': 'none'
        });
        eTitle.textContent = `ENUM  ${en.schema ? `${en.schema}.` : ''}${en.name}`;
        g.appendChild(eTitle);

        en.values.forEach((v, vIdx) => {
          const vt = svgElCreate('text', {
            x: 12, y: 47 + vIdx * 22, fill: pal.textPrimary,
            'font-family': 'ui-monospace, SFMono-Regular, Menlo, monospace',
            'font-size': 11, 'pointer-events': 'none'
          });
          vt.textContent = `• ${v}`;
          g.appendChild(vt);
        });
        tablesLayer.appendChild(g);
      }
    }

    renderSidebarOutline();
    syncToolbarUI();
  }

  function renderSidebarOutline() {
    const q = state.searchQuery.trim().toLowerCase();
    outlineEl.innerHTML = '';

    const matchingTables = state.model.tables.filter((t) => {
      if (!q) return true;
      if (tableDisplayName(t).toLowerCase().includes(q)) return true;
      return t.columns.some((c) => c.name.toLowerCase().includes(q) || c.type.toLowerCase().includes(q));
    });

    if (matchingTables.length > 0) {
      const sec = document.createElement('div');
      sec.className = 'erd-outline-section';
      sec.innerHTML = `<div class="erd-outline-section-title">Tables (${matchingTables.length})</div>`;
      for (const t of matchingTables) {
        const key = tableFullKey(t.schema, t.name);
        const item = document.createElement('div');
        item.className = 'erd-outline-item' + (state.selectedType === 'table' && state.selectedId === key ? ' active' : '');
        item.innerHTML = `
          <span class="erd-outline-dot" style="background:${t.color || '#2563EB'}"></span>
          <span class="erd-outline-name">${escapeHTML(tableDisplayName(t))}</span>
          <span class="erd-outline-meta">${t.columns.length}</span>
        `;
        item.addEventListener('click', () => {
          selectTable(key);
          centerOnTable(key);
        });
        item.addEventListener('mouseenter', () => {
          state.hoveredTableId = key;
          renderAll();
        });
        item.addEventListener('mouseleave', () => {
          if (state.hoveredTableId === key) {
            state.hoveredTableId = '';
            renderAll();
          }
        });
        sec.appendChild(item);
      }
      outlineEl.appendChild(sec);
    }

    const matchingEnums = state.model.enums.filter((en) => !q || en.name.toLowerCase().includes(q));
    if (matchingEnums.length > 0) {
      const sec = document.createElement('div');
      sec.className = 'erd-outline-section';
      sec.innerHTML = `<div class="erd-outline-section-title">Enums (${matchingEnums.length})</div>`;
      for (const en of matchingEnums) {
        const key = tableFullKey(en.schema, en.name);
        const item = document.createElement('div');
        item.className = 'erd-outline-item' + (state.selectedType === 'enum' && state.selectedId === key ? ' active' : '');
        item.innerHTML = `
          <span class="erd-outline-dot" style="background:#7c3aed"></span>
          <span class="erd-outline-name">${escapeHTML(en.name)}</span>
          <span class="erd-outline-meta">${en.values.length}</span>
        `;
        item.addEventListener('click', () => {
          state.selectedType = 'enum';
          state.selectedId = key;
          renderAll();
          emitSelectionChanged();
        });
        sec.appendChild(item);
      }
      outlineEl.appendChild(sec);
    }

    const matchingRels = state.model.relations.filter((r) =>
      !q || r.fromTable.toLowerCase().includes(q) || r.toTable.toLowerCase().includes(q) || (r.name || '').toLowerCase().includes(q)
    );
    if (matchingRels.length > 0) {
      const sec = document.createElement('div');
      sec.className = 'erd-outline-section';
      sec.innerHTML = `<div class="erd-outline-section-title">Relations (${matchingRels.length})</div>`;
      for (const r of matchingRels) {
        const item = document.createElement('div');
        item.className = 'erd-outline-item' + (state.selectedType === 'relation' && state.selectedId === r.id ? ' active' : '');
        item.innerHTML = `
          <span class="erd-outline-dot" style="background:#0891b2"></span>
          <span class="erd-outline-name">${escapeHTML(r.fromTable)} → ${escapeHTML(r.toTable)}</span>
          <span class="erd-outline-meta">${escapeHTML(r.cardinality)}</span>
        `;
        item.addEventListener('click', () => {
          state.selectedType = 'relation';
          state.selectedId = r.id;
          renderAll();
          emitSelectionChanged();
        });
        sec.appendChild(item);
      }
      outlineEl.appendChild(sec);
    }

    statsBadgeEl.textContent = `${state.model.tables.length} tables • ${state.model.relations.length} rels`;
  }

  function escapeHTML(str) {
    return String(str || '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;');
  }

  function syncToolbarUI() {
    btnSyntaxSQL.classList.toggle('active', state.syntax === 'sql');
    btnSyntaxDBML.classList.toggle('active', state.syntax === 'dbml');
    if (dialectSelect.value !== state.dialect) {
      dialectSelect.value = state.dialect;
    }
    btnLinkMode.classList.toggle('active', state.linkMode);
    document.body.classList.toggle('erd-linking', state.linkMode);
    refreshTypePresetsDatalist();
  }

  function refreshTypePresetsDatalist() {
    const types = [...(DIALECT_TYPES[state.dialect] || DIALECT_TYPES.postgresql)];
    for (const en of state.model.enums) types.push(en.name);
    typePresetsList.innerHTML = types.map((t) => `<option value="${escapeHTML(t)}"></option>`).join('');
  }

  // MARK: - Selection, History, Sync to Host

  function pushHistory() {
    const snap = {
      syntax: state.syntax,
      dialect: state.dialect,
      model: cloneModel(state.model)
    };
    state.history = state.history.slice(0, state.historyIndex + 1);
    state.history.push(snap);
    if (state.history.length > 60) state.history.shift();
    state.historyIndex = state.history.length - 1;
  }

  function undo() {
    if (state.historyIndex <= 0) return;
    state.historyIndex -= 1;
    const snap = state.history[state.historyIndex];
    state.syntax = snap.syntax;
    state.dialect = snap.dialect;
    state.model = cloneModel(snap.model);
    renderAll();
    emitSelectionChanged();
    scheduleEmitCode(true);
  }

  function redo() {
    if (state.historyIndex >= state.history.length - 1) return;
    state.historyIndex += 1;
    const snap = state.history[state.historyIndex];
    state.syntax = snap.syntax;
    state.dialect = snap.dialect;
    state.model = cloneModel(snap.model);
    renderAll();
    emitSelectionChanged();
    scheduleEmitCode(true);
  }

  function commitMutation(immediate = false) {
    pushHistory();
    renderAll();
    emitSelectionChanged();
    scheduleEmitCode(immediate);
  }

  function scheduleEmitCode(immediate = false) {
    if (state.suppressEmit) return;
    if (state.emitTimer) clearTimeout(state.emitTimer);
    const send = () => {
      state.emitTimer = null;
      const code = emitCurrentSource();
      const bbox = computeContentBounds();
      postMessage('sqlDDLCodeChanged', {
        code,
        syntax: state.syntax,
        dialect: state.dialect,
        width: Math.round(bbox.width),
        height: Math.round(bbox.height),
        tableCount: state.model.tables.length,
        relationCount: state.model.relations.length
      });
    };
    if (immediate) send();
    else state.emitTimer = setTimeout(send, 80);
  }

  function buildInspectorPayload() {
    let selectedTable = null;
    let selectedRelation = null;
    let selectedEnum = null;

    if (state.selectedType === 'table') {
      const t = state.model.tables.find((x) => tableFullKey(x.schema, x.name) === state.selectedId);
      if (t) {
        const key = tableFullKey(t.schema, t.name);
        const outgoingRels = state.model.relations.filter((r) => tableFullKey(r.fromSchema, r.fromTable) === key);
        const incomingRels = state.model.relations.filter((r) => tableFullKey(r.toSchema, r.toTable) === key);
        selectedTable = {
          key,
          schema: t.schema,
          name: t.name,
          color: t.color || '#2563EB',
          note: t.note || '',
          group: t.group || '',
          collapsed: Boolean(t.collapsed),
          line: t.line || 1,
          columns: t.columns.map((c, idx) => ({
            index: idx,
            id: c.id,
            name: c.name,
            type: c.type,
            pk: Boolean(c.pk),
            notNull: Boolean(c.notNull),
            unique: Boolean(c.unique),
            increment: Boolean(c.increment),
            defaultValue: c.defaultValue || '',
            note: c.note || ''
          })),
          indexes: t.indexes.map((ix, idx) => ({
            index: idx,
            id: ix.id,
            name: ix.name,
            columns: ix.columns,
            unique: Boolean(ix.unique),
            type: ix.type || 'btree'
          })),
          outgoingRelations: outgoingRels.map((r) => ({
            id: r.id, name: r.name, fromColumns: r.fromColumns, toTable: r.toTable, toColumns: r.toColumns, cardinality: r.cardinality, onDelete: r.onDelete
          })),
          incomingRelations: incomingRels.map((r) => ({
            id: r.id, name: r.name, fromTable: r.fromTable, fromColumns: r.fromColumns, toColumns: r.toColumns, cardinality: r.cardinality
          }))
        };
      }
    } else if (state.selectedType === 'relation') {
      const r = state.model.relations.find((x) => x.id === state.selectedId);
      if (r) {
        selectedRelation = {
          id: r.id,
          name: r.name || '',
          fromTable: r.fromSchema ? `${r.fromSchema}.${r.fromTable}` : r.fromTable,
          fromColumns: r.fromColumns,
          toTable: r.toSchema ? `${r.toSchema}.${r.toTable}` : r.toTable,
          toColumns: r.toColumns,
          cardinality: r.cardinality,
          onDelete: r.onDelete || 'NO ACTION',
          onUpdate: r.onUpdate || 'NO ACTION'
        };
      }
    } else if (state.selectedType === 'enum') {
      const en = state.model.enums.find((x) => tableFullKey(x.schema, x.name) === state.selectedId);
      if (en) {
        selectedEnum = {
          key: tableFullKey(en.schema, en.name),
          schema: en.schema,
          name: en.name,
          values: en.values
        };
      }
    }

    return {
      selectedType: selectedTable ? 'table' : (selectedRelation ? 'relation' : (selectedEnum ? 'enum' : 'none')),
      selectedId: state.selectedId,
      syntax: state.syntax,
      dialect: state.dialect,
      tableCount: state.model.tables.length,
      relationCount: state.model.relations.length,
      enumCount: state.model.enums.length,
      allTables: state.model.tables.map((t) => ({
        key: tableFullKey(t.schema, t.name),
        name: tableDisplayName(t),
        columns: t.columns.map((c) => c.name)
      })),
      allEnums: state.model.enums.map((e) => e.name),
      viewOptions: { ...state.viewOptions },
      selectedTable,
      selectedRelation,
      selectedEnum
    };
  }

  function emitSelectionChanged() {
    postMessage('sqlDDLSelectionChanged', buildInspectorPayload());
  }

  function selectTable(key) {
    state.selectedType = 'table';
    state.selectedId = key;
    renderAll();
    emitSelectionChanged();
  }

  function clearSelection() {
    state.selectedType = 'none';
    state.selectedId = '';
    renderAll();
    emitSelectionChanged();
  }

  function centerOnTable(key) {
    const geom = state.cardGeometry.get(key);
    if (!geom) return;
    const rect = svgEl.getBoundingClientRect();
    state.panX = rect.width / 2 - (geom.x + geom.width / 2) * state.scale;
    state.panY = rect.height / 2 - (geom.y + geom.height / 2) * state.scale;
    applyViewportTransform();
  }

  // MARK: - Visual Schema Mutations ("Write Less DDL" Actions)

  function addNewTable(nameOverride) {
    let idx = state.model.tables.length + 1;
    let name = nameOverride || `table_${idx}`;
    while (state.model.tables.some((t) => t.name.toLowerCase() === name.toLowerCase())) {
      idx += 1;
      name = `table_${idx}`;
    }
    const bbox = computeContentBounds();
    const x = state.model.tables.length === 0 ? 80 : Math.round((bbox.minX + bbox.width + 70) / 10) * 10;
    const y = state.model.tables.length === 0 ? 90 : Math.round(bbox.minY / 10) * 10;
    const idType = state.dialect === 'sqlite' ? 'TEXT' : mapTypeForDialect('uuid', state.dialect);
    const idDefault = mapDefaultForDialect('gen_random_uuid()', state.dialect);
    const tsType = mapTypeForDialect('timestamptz', state.dialect);
    const tsDefault = mapDefaultForDialect('now()', state.dialect);

    const tbl = {
      id: makeUniqueId('tbl'),
      schema: '',
      name,
      alias: '',
      color: autoColorForIndex(state.model.tables.length),
      note: '',
      group: '',
      collapsed: false,
      x,
      y,
      line: 1,
      columns: [
        { id: makeUniqueId('col'), name: 'id', type: idType, pk: true, notNull: true, unique: false, increment: false, defaultValue: idDefault, check: '', note: '', line: 1 },
        { id: makeUniqueId('col'), name: 'name', type: mapTypeForDialect('varchar(120)', state.dialect), pk: false, notNull: true, unique: false, increment: false, defaultValue: '', check: '', note: '', line: 1 },
        { id: makeUniqueId('col'), name: 'created_at', type: tsType, pk: false, notNull: true, unique: false, increment: false, defaultValue: tsDefault, check: '', note: '', line: 1 }
      ],
      indexes: []
    };
    state.model.tables.push(tbl);
    const key = tableFullKey(tbl.schema, tbl.name);
    state.selectedType = 'table';
    state.selectedId = key;
    commitMutation(true);
    centerOnTable(key);
    return key;
  }

  function addNewEnum() {
    let idx = state.model.enums.length + 1;
    let name = `status_type_${idx}`;
    while (state.model.enums.some((e) => e.name.toLowerCase() === name.toLowerCase())) {
      idx += 1;
      name = `status_type_${idx}`;
    }
    const bbox = computeContentBounds();
    const en = {
      id: makeUniqueId('enum'),
      schema: '',
      name,
      values: ['DRAFT', 'ACTIVE', 'ARCHIVED'],
      note: '',
      x: Math.round((bbox.minX + bbox.width + 70) / 10) * 10,
      y: Math.round(bbox.minY / 10) * 10,
      line: 1
    };
    state.model.enums.push(en);
    state.selectedType = 'enum';
    state.selectedId = tableFullKey(en.schema, en.name);
    commitMutation(true);
  }

  function createForeignKeyRelationship(opts) {
    const cardinality = opts.cardinality || 'N:1';
    let fromTbl = findTableByRef(opts.fromTable);
    let toTbl = findTableByRef(opts.toTable);
    if (!fromTbl || !toTbl) return null;

    if (cardinality === '1:N') {
      // Flip so the N-side holds the FK column
      const tmp = fromTbl;
      fromTbl = toTbl;
      toTbl = tmp;
    }

    if (cardinality === 'N:M') {
      const pkA = fromTbl.columns.find((c) => c.pk) || { name: 'id', type: mapTypeForDialect('uuid', state.dialect) };
      const pkB = toTbl.columns.find((c) => c.pk) || { name: 'id', type: mapTypeForDialect('uuid', state.dialect) };
      const joinName = (opts.joinTableName || '').trim() || `${fromTbl.name}_${toTbl.name}`;
      const colA = `${singularize(fromTbl.name)}_id`;
      const colB = `${singularize(toTbl.name)}_id`;

      const midX = Math.round(((fromTbl.x + toTbl.x) / 2) / 10) * 10;
      const midY = Math.round((Math.max(fromTbl.y, toTbl.y) + 180) / 10) * 10;

      const joinTbl = {
        id: makeUniqueId('tbl'),
        schema: fromTbl.schema,
        name: joinName,
        alias: '',
        color: '#7C3AED',
        note: `Join table for ${fromTbl.name} <-> ${toTbl.name}`,
        group: fromTbl.group || '',
        collapsed: false,
        x: midX,
        y: midY,
        line: 1,
        columns: [
          { id: makeUniqueId('col'), name: colA, type: pkA.type, pk: true, notNull: true, unique: false, increment: false, defaultValue: '', check: '', note: '', line: 1 },
          { id: makeUniqueId('col'), name: colB, type: pkB.type, pk: true, notNull: true, unique: false, increment: false, defaultValue: '', check: '', note: '', line: 1 }
        ],
        indexes: [
          { id: makeUniqueId('idx'), name: `idx_${joinName}_${colB}`, columns: [colB], unique: false, type: 'btree', where: '', line: 1 }
        ]
      };
      state.model.tables.push(joinTbl);

      const relA = {
        id: makeUniqueId('rel'),
        name: `fk_${joinName}_${fromTbl.name}`,
        fromSchema: joinTbl.schema, fromTable: joinTbl.name, fromColumns: [colA],
        toSchema: fromTbl.schema, toTable: fromTbl.name, toColumns: [pkA.name],
        cardinality: 'N:1', onDelete: opts.onDelete || 'CASCADE', onUpdate: opts.onUpdate || 'NO ACTION', line: 1
      };
      const relB = {
        id: makeUniqueId('rel'),
        name: `fk_${joinName}_${toTbl.name}`,
        fromSchema: joinTbl.schema, fromTable: joinTbl.name, fromColumns: [colB],
        toSchema: toTbl.schema, toTable: toTbl.name, toColumns: [pkB.name],
        cardinality: 'N:1', onDelete: opts.onDelete || 'CASCADE', onUpdate: opts.onUpdate || 'NO ACTION', line: 1
      };
      state.model.relations.push(relA, relB);
      state.selectedType = 'table';
      state.selectedId = tableFullKey(joinTbl.schema, joinTbl.name);
      commitMutation(true);
      return joinTbl.name;
    }

    const toColName = (opts.toColumn || '').trim() || (toTbl.columns.find((c) => c.pk)?.name || 'id');
    const toColObj = toTbl.columns.find((c) => c.name.toLowerCase() === toColName.toLowerCase());
    const inferredType = toColObj ? toColObj.type : mapTypeForDialect('uuid', state.dialect);

    let fromColName = (opts.fromColumn || '').trim();
    if (cardinality === '1:N' || !fromColName) {
      fromColName = `${singularize(toTbl.name)}_id`;
    }

    let existingCol = fromTbl.columns.find((c) => c.name.toLowerCase() === fromColName.toLowerCase());
    if (!existingCol) {
      existingCol = {
        id: makeUniqueId('col'),
        name: fromColName,
        type: inferredType,
        pk: false,
        notNull: opts.notNull !== false,
        unique: cardinality === '1:1',
        increment: false,
        defaultValue: '',
        check: '',
        note: '',
        line: 1
      };
      // Insert right after PKs for clean schema organization
      const lastPkIdx = fromTbl.columns.reduce((acc, c, i) => (c.pk ? i : acc), -1);
      fromTbl.columns.splice(lastPkIdx + 1, 0, existingCol);
    } else if (cardinality === '1:1') {
      existingCol.unique = true;
    }

    if (opts.createIndex !== false && !existingCol.pk && !existingCol.unique) {
      const hasIdx = fromTbl.indexes.some((ix) => ix.columns.length === 1 && ix.columns[0].toLowerCase() === fromColName.toLowerCase());
      if (!hasIdx) {
        fromTbl.indexes.push({
          id: makeUniqueId('idx'),
          name: `idx_${fromTbl.name}_${fromColName}`,
          columns: [fromColName],
          unique: false,
          type: 'btree',
          where: '',
          line: 1
        });
      }
    }

    const rel = {
      id: makeUniqueId('rel'),
      name: (opts.name || '').trim() || `fk_${fromTbl.name}_${toTbl.name}`,
      fromSchema: fromTbl.schema,
      fromTable: fromTbl.name,
      fromColumns: [existingCol.name],
      toSchema: toTbl.schema,
      toTable: toTbl.name,
      toColumns: [toColName],
      cardinality: cardinality === '1:1' ? '1:1' : 'N:1',
      onDelete: opts.onDelete || 'NO ACTION',
      onUpdate: opts.onUpdate || 'NO ACTION',
      line: 1
    };

    state.model.relations.push(rel);
    state.selectedType = 'relation';
    state.selectedId = rel.id;
    commitMutation(true);
    return rel.id;
  }

  function applyQuickShorthand(shorthandText, replaceExisting = false) {
    const parsed = parseQuickShorthand(shorthandText);
    if (parsed.tables.length === 0) return 0;

    const bbox = computeContentBounds();
    let offsetX = state.model.tables.length === 0 ? 80 : Math.round((bbox.minX + bbox.width + 80) / 10) * 10;
    let offsetY = state.model.tables.length === 0 ? 90 : Math.round(bbox.minY / 10) * 10;

    for (const nt of parsed.tables) {
      const key = tableFullKey(nt.schema, nt.name);
      const existingIdx = state.model.tables.findIndex((t) => tableFullKey(t.schema, t.name) === key);
      if (existingIdx >= 0) {
        if (replaceExisting) {
          nt.x = state.model.tables[existingIdx].x;
          nt.y = state.model.tables[existingIdx].y;
          state.model.tables[existingIdx] = nt;
        } else {
          // Merge columns & indexes cleanly into existing table!
          const target = state.model.tables[existingIdx];
          for (const nc of nt.columns) {
            if (!target.columns.some((c) => c.name.toLowerCase() === nc.name.toLowerCase())) {
              target.columns.push(nc);
            }
          }
          for (const nix of nt.indexes) {
            if (!target.indexes.some((ix) => ix.name.toLowerCase() === nix.name.toLowerCase())) {
              target.indexes.push(nix);
            }
          }
          if (nt.note) target.note = nt.note;
        }
      } else {
        nt.x = offsetX;
        nt.y = offsetY;
        const dims = computeTableCardDimensions(nt);
        offsetY += dims.height + 40;
        state.model.tables.push(nt);
      }
    }

    for (const nr of parsed.relations) {
      const dup = state.model.relations.some((r) =>
        r.fromTable.toLowerCase() === nr.fromTable.toLowerCase()
        && r.toTable.toLowerCase() === nr.toTable.toLowerCase()
        && r.fromColumns.join(',').toLowerCase() === nr.fromColumns.join(',').toLowerCase()
      );
      if (!dup) state.model.relations.push(nr);
    }

    autoNameConstraintsAndIndexes(state.model);
    const lastTbl = parsed.tables[parsed.tables.length - 1];
    state.selectedType = 'table';
    state.selectedId = tableFullKey(lastTbl.schema, lastTbl.name);
    commitMutation(true);
    return parsed.tables.length;
  }

  function convertSyntax(targetSyntax) {
    if (targetSyntax !== 'sql' && targetSyntax !== 'dbml') return;
    if (state.syntax === targetSyntax) return;
    state.syntax = targetSyntax;
    commitMutation(true);
  }

  function convertDialect(targetDialect) {
    if (!DIALECT_TYPES[targetDialect]) return;
    if (state.dialect === targetDialect) return;
    state.dialect = targetDialect;
    const enumNames = new Set(state.model.enums.map((e) => e.name.toLowerCase()));
    for (const t of state.model.tables) {
      for (const c of t.columns) {
        const mapped = mapTypeForDialect(c.type, targetDialect, enumNames);
        if (mapped) c.type = mapped;
        if (c.defaultValue) {
          c.defaultValue = mapDefaultForDialect(c.defaultValue, targetDialect);
        }
      }
    }
    commitMutation(true);
  }

  function deleteSelected() {
    if (state.selectedType === 'table') {
      const key = state.selectedId;
      state.model.tables = state.model.tables.filter((t) => tableFullKey(t.schema, t.name) !== key);
      state.model.relations = state.model.relations.filter((r) =>
        tableFullKey(r.fromSchema, r.fromTable) !== key && tableFullKey(r.toSchema, r.toTable) !== key
      );
      state.selectedType = 'none';
      state.selectedId = '';
      commitMutation(true);
    } else if (state.selectedType === 'relation') {
      state.model.relations = state.model.relations.filter((r) => r.id !== state.selectedId);
      state.selectedType = 'none';
      state.selectedId = '';
      commitMutation(true);
    } else if (state.selectedType === 'enum') {
      state.model.enums = state.model.enums.filter((e) => tableFullKey(e.schema, e.name) !== state.selectedId);
      state.selectedType = 'none';
      state.selectedId = '';
      commitMutation(true);
    }
  }

  // MARK: - Modals UI Wiring

  function openComposerModal(prefill) {
    composerPreviewTitle.textContent = state.syntax === 'dbml'
      ? 'Live Generated DBML Preview'
      : `Live Generated ${dialectSelect.options[dialectSelect.selectedIndex]?.text || state.dialect} DDL`;
    if (prefill !== undefined) {
      composerInput.value = prefill;
    } else if (!composerInput.value.trim()) {
      const sampleTarget = state.model.tables[0]?.name || 'users';
      composerInput.value = `invoices #0891B2\n  id uuid pk = gen_random_uuid()\n  ${singularize(sampleTarget)}_id -> ${sampleTarget}.id nn idx\n  invoice_no varchar(40) uq nn\n  total_minor bigint = 0 nn "Amount in minor units"\n  issued_at timestamptz = now() nn\n`;
    }
    composerBackdrop.classList.remove('erd-hidden');
    updateComposerPreview();
    setTimeout(() => composerInput.focus(), 30);
  }

  function updateComposerPreview() {
    const parsed = parseQuickShorthand(composerInput.value);
    if (parsed.tables.length === 0) {
      composerPreview.textContent = '-- Type a table name followed by indented columns\n-- Example:\n-- payments #059669\n--   id uuid pk\n--   order_id -> orders.id nn idx';
      composerSummary.textContent = '';
      return;
    }
    const previewModel = {
      tables: parsed.tables,
      relations: parsed.relations,
      enums: [],
      groups: []
    };
    autoNameConstraintsAndIndexes(previewModel);
    composerPreview.textContent = state.syntax === 'dbml'
      ? emitDBML(previewModel, false)
      : emitSQL(previewModel, state.dialect, false);
    const idxCount = parsed.tables.reduce((acc, t) => acc + t.indexes.length, 0);
    composerSummary.textContent = `${parsed.tables.length} tbl • ${parsed.relations.length} FK • ${idxCount} idx`;
  }

  composerInput.addEventListener('input', updateComposerPreview);
  document.querySelectorAll('.erd-chip').forEach((chip) => {
    chip.addEventListener('click', () => {
      const snip = chip.dataset.snippet || '';
      const start = composerInput.selectionStart;
      const end = composerInput.selectionEnd;
      const val = composerInput.value;
      composerInput.value = val.slice(0, start) + snip + val.slice(end);
      composerInput.selectionStart = composerInput.selectionEnd = start + snip.length;
      composerInput.focus();
      updateComposerPreview();
    });
  });
  composerCloseBtn.addEventListener('click', () => composerBackdrop.classList.add('erd-hidden'));
  composerCancelBtn.addEventListener('click', () => composerBackdrop.classList.add('erd-hidden'));
  composerApplyBtn.addEventListener('click', () => {
    const added = applyQuickShorthand(composerInput.value, composerReplaceChk.checked);
    if (added > 0) {
      composerInput.value = '';
      composerBackdrop.classList.add('erd-hidden');
    }
  });

  // FK Wizard Modal
  function populateFKModalSelects(fromTableName, fromColName, toTableName, toColName) {
    const tables = state.model.tables;
    if (tables.length === 0) return;

    const optsHTML = tables.map((t) => {
      const disp = tableDisplayName(t);
      return `<option value="${escapeHTML(disp)}">${escapeHTML(disp)}</option>`;
    }).join('');
    fkFromTableSel.innerHTML = optsHTML;
    fkToTableSel.innerHTML = optsHTML;

    if (fromTableName) fkFromTableSel.value = fromTableName;
    if (toTableName) fkToTableSel.value = toTableName;
    else if (tables.length > 1) {
      const alt = tables.find((t) => tableDisplayName(t) !== fkFromTableSel.value);
      if (alt) fkToTableSel.value = tableDisplayName(alt);
    }

    function refreshCols() {
      const fTbl = findTableByRef(fkFromTableSel.value);
      const tTbl = findTableByRef(fkToTableSel.value);
      fkFromColsList.innerHTML = (fTbl ? fTbl.columns : []).map((c) => `<option value="${escapeHTML(c.name)}"></option>`).join('');
      const toCols = tTbl ? tTbl.columns : [];
      fkToColSel.innerHTML = toCols.map((c) => `<option value="${escapeHTML(c.name)}">${escapeHTML(c.name)} (${escapeHTML(c.type)})</option>`).join('');
      const defaultToCol = toColName && toCols.some((c) => c.name === toColName)
        ? toColName
        : (toCols.find((c) => c.pk)?.name || toCols[0]?.name || 'id');
      fkToColSel.value = defaultToCol;

      if (!fromColName && tTbl) {
        fkFromColInput.value = `${singularize(tTbl.name)}_id`;
      } else if (fromColName) {
        fkFromColInput.value = fromColName;
      }

      const fName = fTbl ? fTbl.name : 'a';
      const tName = tTbl ? tTbl.name : 'b';
      fkNameInput.value = `fk_${fName}_${tName}`;
      fkJoinNameInput.value = `${fName}_${tName}`;
    }

    fkFromTableSel.onchange = () => { fromColName = ''; refreshCols(); };
    fkToTableSel.onchange = () => { fromColName = ''; toColName = ''; refreshCols(); };
    fkCardSel.onchange = () => {
      fkJoinWrap.classList.toggle('erd-hidden', fkCardSel.value !== 'N:M');
    };

    fkCardSel.value = 'N:1';
    fkJoinWrap.classList.add('erd-hidden');
    fkOnDeleteSel.value = 'NO ACTION';
    fkOnUpdateSel.value = 'NO ACTION';
    fkNotNullChk.checked = true;
    fkCreateIdxChk.checked = true;
    refreshCols();
    fkBackdrop.classList.remove('erd-hidden');
  }

  fkCloseBtn.addEventListener('click', () => fkBackdrop.classList.add('erd-hidden'));
  fkCancelBtn.addEventListener('click', () => fkBackdrop.classList.add('erd-hidden'));
  fkConfirmBtn.addEventListener('click', () => {
    createForeignKeyRelationship({
      cardinality: fkCardSel.value,
      fromTable: fkFromTableSel.value,
      fromColumn: fkFromColInput.value,
      toTable: fkToTableSel.value,
      toColumn: fkToColSel.value,
      joinTableName: fkJoinNameInput.value,
      name: fkNameInput.value,
      onDelete: fkOnDeleteSel.value,
      onUpdate: fkOnUpdateSel.value,
      notNull: fkNotNullChk.checked,
      createIndex: fkCreateIdxChk.checked
    });
    fkBackdrop.classList.add('erd-hidden');
  });

  // Inline Column Quick Editor Modal
  function openColumnModal(tableKey, colIndex) {
    const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === tableKey);
    if (!tbl) return;
    const isNew = colIndex === null || colIndex === undefined || colIndex < 0;
    state.editingColumnCtx = { tableKey, colIndex: isNew ? -1 : colIndex };
    refreshTypePresetsDatalist();

    if (isNew) {
      colModalTitle.textContent = `Add Column to ${tableDisplayName(tbl)}`;
      colNameInput.value = `column_${tbl.columns.length + 1}`;
      colTypeInput.value = mapTypeForDialect('varchar(255)', state.dialect);
      colPkChk.checked = false;
      colNnChk.checked = true;
      colUqChk.checked = false;
      colAiChk.checked = false;
      colDefaultInput.value = '';
      colNoteInput.value = '';
      colDeleteBtn.classList.add('erd-hidden');
    } else {
      const col = tbl.columns[colIndex];
      colModalTitle.textContent = `Edit ${tableDisplayName(tbl)}.${col.name}`;
      colNameInput.value = col.name;
      colTypeInput.value = col.type;
      colPkChk.checked = Boolean(col.pk);
      colNnChk.checked = Boolean(col.notNull);
      colUqChk.checked = Boolean(col.unique);
      colAiChk.checked = Boolean(col.increment);
      colDefaultInput.value = col.defaultValue || '';
      colNoteInput.value = col.note || '';
      colDeleteBtn.classList.remove('erd-hidden');
    }
    colBackdrop.classList.remove('erd-hidden');
    setTimeout(() => { colNameInput.focus(); colNameInput.select(); }, 30);
  }

  colCloseBtn.addEventListener('click', () => colBackdrop.classList.add('erd-hidden'));
  colCancelBtn.addEventListener('click', () => colBackdrop.classList.add('erd-hidden'));
  colSaveBtn.addEventListener('click', () => {
    const ctx = state.editingColumnCtx;
    if (!ctx) return;
    const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === ctx.tableKey);
    if (!tbl) return;
    const newName = colNameInput.value.trim().replace(/\s+/g, '_');
    if (!newName) return;
    const newType = colTypeInput.value.trim() || 'varchar(255)';

    if (ctx.colIndex < 0) {
      tbl.columns.push({
        id: makeUniqueId('col'),
        name: newName,
        type: newType,
        pk: colPkChk.checked,
        notNull: colPkChk.checked || colNnChk.checked,
        unique: colUqChk.checked,
        increment: colAiChk.checked,
        defaultValue: colDefaultInput.value.trim(),
        check: '',
        note: colNoteInput.value.trim(),
        line: 1
      });
    } else {
      const col = tbl.columns[ctx.colIndex];
      const oldName = col.name;
      col.name = newName;
      col.type = newType;
      col.pk = colPkChk.checked;
      col.notNull = colPkChk.checked || colNnChk.checked;
      col.unique = colUqChk.checked;
      col.increment = colAiChk.checked;
      col.defaultValue = colDefaultInput.value.trim();
      col.note = colNoteInput.value.trim();

      // Propagate column rename across relations and indexes!
      if (oldName !== newName) {
        const key = ctx.tableKey;
        for (const r of state.model.relations) {
          if (tableFullKey(r.fromSchema, r.fromTable) === key) {
            r.fromColumns = r.fromColumns.map((c) => (c.toLowerCase() === oldName.toLowerCase() ? newName : c));
          }
          if (tableFullKey(r.toSchema, r.toTable) === key) {
            r.toColumns = r.toColumns.map((c) => (c.toLowerCase() === oldName.toLowerCase() ? newName : c));
          }
        }
        for (const ix of tbl.indexes) {
          ix.columns = ix.columns.map((c) => (c.toLowerCase() === oldName.toLowerCase() ? newName : c));
        }
      }
    }
    colBackdrop.classList.add('erd-hidden');
    commitMutation(true);
  });

  colDeleteBtn.addEventListener('click', () => {
    const ctx = state.editingColumnCtx;
    if (!ctx || ctx.colIndex < 0) return;
    const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === ctx.tableKey);
    if (!tbl) return;
    const removed = tbl.columns.splice(ctx.colIndex, 1)[0];
    if (removed) {
      const key = ctx.tableKey;
      state.model.relations = state.model.relations.filter((r) => {
        if (tableFullKey(r.fromSchema, r.fromTable) === key && r.fromColumns.some((c) => c.toLowerCase() === removed.name.toLowerCase())) return false;
        if (tableFullKey(r.toSchema, r.toTable) === key && r.toColumns.some((c) => c.toLowerCase() === removed.name.toLowerCase())) return false;
        return true;
      });
    }
    colBackdrop.classList.add('erd-hidden');
    commitMutation(true);
  });

  colNameInput.addEventListener('keydown', (ev) => {
    if (ev.key === 'Enter') { ev.preventDefault(); colSaveBtn.click(); }
  });
  colTypeInput.addEventListener('keydown', (ev) => {
    if (ev.key === 'Enter') { ev.preventDefault(); colSaveBtn.click(); }
  });

  // MARK: - Pointer & Canvas Interactions (Drag Tables, Drag-to-Connect FKs, Pan, Zoom, Hover)

  function clientToWorld(clientX, clientY) {
    const rect = svgEl.getBoundingClientRect();
    return {
      x: (clientX - rect.left - state.panX) / state.scale,
      y: (clientY - rect.top - state.panY) / state.scale
    };
  }

  function tableAtWorldPoint(pt) {
    const entries = [...state.cardGeometry.entries()].reverse();
    for (const [key, g] of entries) {
      if (pt.x >= g.x && pt.x <= g.x + g.width && pt.y >= g.y && pt.y <= g.y + g.height) {
        let hitCol = '';
        if (!g.table.collapsed && pt.y >= g.y + CARD_HEADER_H) {
          const idx = Math.floor((pt.y - (g.y + CARD_HEADER_H)) / CARD_ROW_H);
          if (idx >= 0 && idx < g.table.columns.length) {
            hitCol = g.table.columns[idx].name;
          }
        }
        return { key, geom: g, colName: hitCol };
      }
    }
    return null;
  }

  function showTooltip(html, clientX, clientY) {
    tooltipEl.innerHTML = html;
    tooltipEl.classList.remove('erd-hidden');
    const stageRect = svgEl.getBoundingClientRect();
    const lx = Math.min(stageRect.width - 280, Math.max(10, clientX - stageRect.left + 14));
    const ly = Math.min(stageRect.height - 80, Math.max(48, clientY - stageRect.top + 14));
    tooltipEl.style.left = `${lx}px`;
    tooltipEl.style.top = `${ly}px`;
  }

  function hideTooltip() {
    tooltipEl.classList.add('erd-hidden');
  }

  svgEl.addEventListener('pointerdown', (ev) => {
    if (ev.button !== 0 && ev.button !== 1) return;
    hideTooltip();

    const target = ev.target;

    // Quick-add column button on table header or footer
    const addBtn = target.closest && target.closest('[data-action="quick-add-col"]');
    if (addBtn) {
      ev.stopPropagation();
      const tKey = addBtn.getAttribute('data-table-key');
      if (tKey) {
        selectTable(tKey);
        openColumnModal(tKey, -1);
      }
      return;
    }

    // Drag from column FK port
    if (target.classList && target.classList.contains('erd-port')) {
      ev.stopPropagation();
      const fromKey = target.getAttribute('data-port-table');
      const fromCol = target.getAttribute('data-port-col');
      const pt = clientToWorld(ev.clientX, ev.clientY);
      state.dragState = {
        mode: 'connect',
        fromKey,
        fromCol,
        startX: pt.x,
        startY: pt.y,
        curX: pt.x,
        curY: pt.y
      };
      svgEl.setPointerCapture(ev.pointerId);
      return;
    }

    // Click relationship connector
    const relHit = target.closest && target.closest('[data-rel-id]');
    if (relHit && !state.spacePressed) {
      ev.stopPropagation();
      const relId = relHit.getAttribute('data-rel-id');
      state.selectedType = 'relation';
      state.selectedId = relId;
      renderAll();
      emitSelectionChanged();
      return;
    }

    // Click enum card
    const enumCard = target.closest && target.closest('[data-enum-key]');
    if (enumCard && !state.spacePressed) {
      ev.stopPropagation();
      const eKey = enumCard.getAttribute('data-enum-key');
      const en = state.model.enums.find((e) => tableFullKey(e.schema, e.name) === eKey);
      if (en) {
        state.selectedType = 'enum';
        state.selectedId = eKey;
        const pt = clientToWorld(ev.clientX, ev.clientY);
        state.dragState = {
          mode: 'drag-enum',
          enumObj: en,
          startPt: pt,
          origX: en.x || 0,
          origY: en.y || 0,
          moved: false
        };
        svgEl.setPointerCapture(ev.pointerId);
        renderAll();
        emitSelectionChanged();
      }
      return;
    }

    // Click / drag table card
    const tableCard = target.closest && target.closest('[data-table-key]');
    if (tableCard && !state.spacePressed) {
      ev.stopPropagation();
      const tKey = tableCard.getAttribute('data-table-key');
      const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === tKey);
      if (!tbl) return;

      // Link FK mode: first click sets source, second click opens FK Wizard!
      if (state.linkMode) {
        const colRow = target.closest && target.closest('[data-col-name]');
        const colName = colRow ? colRow.getAttribute('data-col-name') : '';
        if (!state.linkPendingSource) {
          state.linkPendingSource = { tableName: tableDisplayName(tbl), colName };
          selectTable(tKey);
        } else {
          const src = state.linkPendingSource;
          state.linkPendingSource = null;
          state.linkMode = false;
          syncToolbarUI();
          populateFKModalSelects(src.tableName, src.colName, tableDisplayName(tbl), colName);
        }
        return;
      }

      selectTable(tKey);
      const pt = clientToWorld(ev.clientX, ev.clientY);
      state.dragState = {
        mode: 'drag-table',
        table: tbl,
        startPt: pt,
        origX: tbl.x,
        origY: tbl.y,
        moved: false
      };
      svgEl.setPointerCapture(ev.pointerId);
      return;
    }

    // Empty canvas -> pan (and clear selection if click without drag)
    state.dragState = {
      mode: 'pan',
      startClientX: ev.clientX,
      startClientY: ev.clientY,
      origPanX: state.panX,
      origPanY: state.panY,
      moved: false
    };
    svgEl.setPointerCapture(ev.pointerId);
  });

  svgEl.addEventListener('pointermove', (ev) => {
    const ds = state.dragState;
    if (ds) {
      hideTooltip();
      if (ds.mode === 'pan') {
        const dx = ev.clientX - ds.startClientX;
        const dy = ev.clientY - ds.startClientY;
        if (Math.abs(dx) > 3 || Math.abs(dy) > 3) ds.moved = true;
        state.panX = ds.origPanX + dx;
        state.panY = ds.origPanY + dy;
        applyViewportTransform();
      } else if (ds.mode === 'drag-table') {
        const pt = clientToWorld(ev.clientX, ev.clientY);
        const dx = pt.x - ds.startPt.x;
        const dy = pt.y - ds.startPt.y;
        if (Math.abs(dx) > 2 || Math.abs(dy) > 2) ds.moved = true;
        ds.table.x = Math.round((ds.origX + dx) / 10) * 10;
        ds.table.y = Math.round((ds.origY + dy) / 10) * 10;
        renderAll();
      } else if (ds.mode === 'drag-enum') {
        const pt = clientToWorld(ev.clientX, ev.clientY);
        const dx = pt.x - ds.startPt.x;
        const dy = pt.y - ds.startPt.y;
        if (Math.abs(dx) > 2 || Math.abs(dy) > 2) ds.moved = true;
        ds.enumObj.x = Math.round((ds.origX + dx) / 10) * 10;
        ds.enumObj.y = Math.round((ds.origY + dy) / 10) * 10;
        renderAll();
      } else if (ds.mode === 'connect') {
        const pt = clientToWorld(ev.clientX, ev.clientY);
        ds.curX = pt.x;
        ds.curY = pt.y;
        overlayLayer.innerHTML = '';
        overlayLayer.appendChild(svgElCreate('line', {
          x1: ds.startX, y1: ds.startY, x2: ds.curX, y2: ds.curY,
          stroke: themePalette().relHighlight,
          'stroke-width': 2.2,
          'stroke-dasharray': '5 4',
          'pointer-events': 'none'
        }));
      }
      return;
    }

    // Hover highlighting & tooltips
    const target = ev.target;
    const relHit = target.closest && target.closest('[data-rel-id]');
    if (relHit) {
      const rid = relHit.getAttribute('data-rel-id');
      if (state.hoveredRelId !== rid || state.hoveredTableId) {
        state.hoveredRelId = rid;
        state.hoveredTableId = '';
        renderAll();
      }
      const r = state.model.relations.find((x) => x.id === rid);
      if (r) {
        const actions = [];
        if (r.onDelete && r.onDelete !== 'NO ACTION') actions.push(`ON DELETE ${r.onDelete}`);
        if (r.onUpdate && r.onUpdate !== 'NO ACTION') actions.push(`ON UPDATE ${r.onUpdate}`);
        showTooltip(
          `<div class="erd-tt-code">${escapeHTML(r.fromTable)}.${escapeHTML(r.fromColumns.join(','))} → ${escapeHTML(r.toTable)}.${escapeHTML(r.toColumns.join(','))}</div>`
          + `<div class="erd-tt-muted">${escapeHTML(r.cardinality)}${r.name ? ' • ' + escapeHTML(r.name) : ''}${actions.length ? ' • ' + escapeHTML(actions.join(' / ')) : ''}</div>`,
          ev.clientX, ev.clientY
        );
      }
      return;
    }

    const colRow = target.closest && target.closest('[data-col-name]');
    const tableCard = target.closest && target.closest('[data-table-key]');
    if (tableCard) {
      const tKey = tableCard.getAttribute('data-table-key');
      if (state.hoveredTableId !== tKey || state.hoveredRelId) {
        state.hoveredTableId = tKey;
        state.hoveredRelId = '';
        renderAll();
      }
      const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === tKey);
      if (colRow && tbl) {
        const cIdx = Number(colRow.getAttribute('data-col-index'));
        const col = tbl.columns[cIdx];
        if (col && (col.note || col.defaultValue || col.check)) {
          const extras = [];
          if (col.defaultValue) extras.push(`DEFAULT ${col.defaultValue}`);
          if (col.check) extras.push(`CHECK (${col.check})`);
          showTooltip(
            `<div class="erd-tt-code">${escapeHTML(tbl.name)}.${escapeHTML(col.name)} : ${escapeHTML(col.type)}</div>`
            + (col.note ? `<div>${escapeHTML(col.note)}</div>` : '')
            + (extras.length ? `<div class="erd-tt-muted">${escapeHTML(extras.join(' • '))}</div>` : ''),
            ev.clientX, ev.clientY
          );
          return;
        }
      } else if (tbl && tbl.note) {
        showTooltip(
          `<div class="erd-tt-code">${escapeHTML(tableDisplayName(tbl))}</div><div>${escapeHTML(tbl.note)}</div>`,
          ev.clientX, ev.clientY
        );
        return;
      }
      hideTooltip();
      return;
    }

    if (state.hoveredTableId || state.hoveredRelId) {
      state.hoveredTableId = '';
      state.hoveredRelId = '';
      renderAll();
    }
    hideTooltip();
  });

  svgEl.addEventListener('pointerup', (ev) => {
    const ds = state.dragState;
    if (!ds) return;
    state.dragState = null;
    try { svgEl.releasePointerCapture(ev.pointerId); } catch (_) {}

    if (ds.mode === 'pan') {
      if (!ds.moved) {
        state.linkPendingSource = null;
        clearSelection();
      }
    } else if (ds.mode === 'drag-table' || ds.mode === 'drag-enum') {
      if (ds.moved) {
        pushHistory();
        scheduleEmitCode(false);
      }
    } else if (ds.mode === 'connect') {
      overlayLayer.innerHTML = '';
      const pt = clientToWorld(ev.clientX, ev.clientY);
      const hit = tableAtWorldPoint(pt);
      if (hit) {
        const fromGeom = state.cardGeometry.get(ds.fromKey);
        if (fromGeom) {
          populateFKModalSelects(
            tableDisplayName(fromGeom.table),
            ds.fromCol,
            tableDisplayName(hit.geom.table),
            hit.colName
          );
        }
      }
    }
  });

  // Double-click column -> inline editor; double-click header -> jump to code line
  svgEl.addEventListener('dblclick', (ev) => {
    const target = ev.target;
    const colRow = target.closest && target.closest('[data-col-name]');
    if (colRow) {
      ev.stopPropagation();
      const tKey = colRow.getAttribute('data-table-key');
      const cIdx = Number(colRow.getAttribute('data-col-index'));
      if (tKey && !Number.isNaN(cIdx)) {
        openColumnModal(tKey, cIdx);
      }
      return;
    }
    const hdr = target.closest && target.closest('[data-table-header]');
    if (hdr) {
      ev.stopPropagation();
      const tKey = hdr.getAttribute('data-table-header');
      const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === tKey);
      if (tbl && tbl.line) {
        postMessage('sqlDDLNavigateToLine', { line: tbl.line, label: tableDisplayName(tbl) });
      }
    }
  });

  // Mouse wheel & trackpad pinch zoom
  svgEl.addEventListener('wheel', (ev) => {
    ev.preventDefault();
    const rect = svgEl.getBoundingClientRect();
    const mx = ev.clientX - rect.left;
    const my = ev.clientY - rect.top;
    if (ev.ctrlKey || ev.metaKey) {
      const factor = ev.deltaY < 0 ? 1.1 : 0.91;
      const nextScale = Math.max(0.2, Math.min(3.0, state.scale * factor));
      state.panX = mx - ((mx - state.panX) / state.scale) * nextScale;
      state.panY = my - ((my - state.panY) / state.scale) * nextScale;
      state.scale = nextScale;
      applyViewportTransform();
      postMessage('zoomChanged', { zoomPercent: Math.round(state.scale * 100) });
    } else {
      state.panX -= ev.deltaX;
      state.panY -= ev.deltaY;
      applyViewportTransform();
    }
  }, { passive: false });

  // Toolbar Button Listeners
  sidebarCollapseBtn.addEventListener('click', () => {
    sidebarEl.classList.add('erd-collapsed');
    sidebarExpandBtn.classList.remove('erd-hidden');
  });
  sidebarExpandBtn.addEventListener('click', () => {
    sidebarEl.classList.remove('erd-collapsed');
    sidebarExpandBtn.classList.add('erd-hidden');
  });
  searchEl.addEventListener('input', () => {
    state.searchQuery = searchEl.value;
    renderSidebarOutline();
  });
  btnAddTable.addEventListener('click', () => addNewTable());
  btnSidebarAddTable.addEventListener('click', () => addNewTable());
  btnSidebarAddEnum.addEventListener('click', () => addNewEnum());
  btnComposer.addEventListener('click', () => openComposerModal());
  btnLinkMode.addEventListener('click', () => {
    state.linkMode = !state.linkMode;
    state.linkPendingSource = null;
    syncToolbarUI();
  });
  btnAutoLayout.addEventListener('click', () => {
    runAutoLayout(true);
    commitMutation(true);
    window.zoomToFit();
  });
  btnFormat.addEventListener('click', () => {
    autoNameConstraintsAndIndexes(state.model);
    commitMutation(true);
  });
  btnSyntaxSQL.addEventListener('click', () => convertSyntax('sql'));
  btnSyntaxDBML.addEventListener('click', () => convertSyntax('dbml'));
  dialectSelect.addEventListener('change', () => convertDialect(dialectSelect.value));
  btnUndo.addEventListener('click', undo);
  btnRedo.addEventListener('click', redo);
  btnPUML.addEventListener('click', () => {
    const puml = emitPlantUMLER(state.model);
    postMessage('sqlDDLOpenPlantUMLER', { code: puml, title: 'ER Diagram' });
  });

  // Keyboard shortcuts (when not typing in inputs)
  window.addEventListener('keydown', (ev) => {
    const tag = (ev.target && ev.target.tagName || '').toLowerCase();
    const isInput = tag === 'input' || tag === 'textarea' || tag === 'select';
    if (ev.key === 'Escape') {
      composerBackdrop.classList.add('erd-hidden');
      fkBackdrop.classList.add('erd-hidden');
      colBackdrop.classList.add('erd-hidden');
      state.linkMode = false;
      state.linkPendingSource = null;
      syncToolbarUI();
      return;
    }
    if (isInput) return;

    if ((ev.metaKey || ev.ctrlKey) && ev.key.toLowerCase() === 'z') {
      ev.preventDefault();
      if (ev.shiftKey) redo(); else undo();
      return;
    }
    if (ev.code === 'Space') {
      state.spacePressed = true;
      svgEl.style.cursor = 'grab';
      return;
    }
    if (ev.key === 'Backspace' || ev.key === 'Delete') {
      if (state.selectedType !== 'none') {
        ev.preventDefault();
        deleteSelected();
      }
      return;
    }
    const low = ev.key.toLowerCase();
    if (low === 'n' || low === 't') { addNewTable(); }
    else if (low === 'k') { openComposerModal(); }
    else if (low === 'c') { state.linkMode = !state.linkMode; syncToolbarUI(); }
    else if (low === 'l') { runAutoLayout(true); commitMutation(true); window.zoomToFit(); }
    else if (ev.key === '[') {
      const collapsed = sidebarEl.classList.toggle('erd-collapsed');
      sidebarExpandBtn.classList.toggle('erd-hidden', !collapsed);
    }
  });

  window.addEventListener('keyup', (ev) => {
    if (ev.code === 'Space') {
      state.spacePressed = false;
      svgEl.style.cursor = 'default';
    }
  });

  // MARK: - Host Public API (called by macOS / Windows / Android bridges)

  window.importSQLDDL = function (source, docId, revision, syntaxHint) {
    const start = performance.now();
    try {
      const text = String(source || '');
      const layoutMeta = extractLayoutMeta(text);
      const detectedSyntax = detectSyntaxFromSource(text, syntaxHint);
      const detectedDialect = detectDialectFromSource(text, layoutMeta);

      const parsed = detectedSyntax === 'dbml' ? parseDBML(text) : parseSQL(text);

      // Carry over existing in-memory positions/colors when editing same doc without layout comments
      const prevCoords = new Map();
      const switchedDoc = state.docIdentity !== (docId || '');
      if (!switchedDoc) {
        for (const t of state.model.tables) {
          prevCoords.set(tableFullKey(t.schema, t.name), { x: t.x, y: t.y, color: t.color, collapsed: t.collapsed, group: t.group });
        }
      }

      let anyMissingCoords = false;
      for (const t of parsed.tables) {
        const key = tableFullKey(t.schema, t.name);
        const saved = layoutMeta && layoutMeta.tables && layoutMeta.tables[key];
        const prev = prevCoords.get(key);
        if (saved && Number.isFinite(saved.x) && Number.isFinite(saved.y)) {
          t.x = saved.x;
          t.y = saved.y;
          if (saved.color) t.color = saved.color;
          if (saved.collapsed) t.collapsed = true;
          if (saved.group && !t.group) t.group = saved.group;
        } else if (prev && Number.isFinite(prev.x) && Number.isFinite(prev.y)) {
          t.x = prev.x;
          t.y = prev.y;
          if (!t.color && prev.color) t.color = prev.color;
          t.collapsed = prev.collapsed;
        } else {
          anyMissingCoords = true;
        }
      }

      for (const en of parsed.enums) {
        const key = tableFullKey(en.schema, en.name);
        const saved = layoutMeta && layoutMeta.enums && layoutMeta.enums[key];
        if (saved && Number.isFinite(saved.x) && Number.isFinite(saved.y)) {
          en.x = saved.x;
          en.y = saved.y;
        } else {
          anyMissingCoords = true;
        }
      }

      if (layoutMeta && (layoutMeta.routing === 'orthogonal' || layoutMeta.routing === 'curved')) {
        state.viewOptions.routing = layoutMeta.routing;
      }

      state.docIdentity = docId || '';
      state.importRevision = revision || 0;
      state.syntax = detectedSyntax;
      state.dialect = detectedDialect;
      state.suppressEmit = true;
      state.model = parsed;

      if (anyMissingCoords) {
        runAutoLayout(false);
      }

      // Preserve selection if still valid
      if (state.selectedType === 'table' && !state.model.tables.some((t) => tableFullKey(t.schema, t.name) === state.selectedId)) {
        state.selectedType = 'none'; state.selectedId = '';
      } else if (state.selectedType === 'relation' && !state.model.relations.some((r) => r.id === state.selectedId)) {
        state.selectedType = 'none'; state.selectedId = '';
      } else if (state.selectedType === 'enum' && !state.model.enums.some((e) => tableFullKey(e.schema, e.name) === state.selectedId)) {
        state.selectedType = 'none'; state.selectedId = '';
      }

      if (switchedDoc) {
        state.history = [{ syntax: state.syntax, dialect: state.dialect, model: cloneModel(state.model) }];
        state.historyIndex = 0;
      }

      renderAll();
      emitSelectionChanged();

      if (switchedDoc && (state.model.tables.length > 0 || state.model.enums.length > 0)) {
        window.zoomToFit();
      }
      state.suppressEmit = false;

      const bbox = computeContentBounds();
      postMessage('sqlDDLRendered', {
        width: Math.round(bbox.width),
        height: Math.round(bbox.height),
        durationMs: Math.max(1, Math.round(performance.now() - start)),
        zoomPercent: Math.round(state.scale * 100),
        tableCount: state.model.tables.length,
        relationCount: state.model.relations.length,
        syntax: state.syntax,
        dialect: state.dialect
      });
    } catch (err) {
      state.suppressEmit = false;
      postMessage('sqlDDLImportError', {
        line: 1,
        message: err && err.message ? err.message : 'Failed parsing SQL / DBML schema.'
      });
    }
  };

  window.runSQLDDLAction = function (action, payload) {
    const p = payload || {};
    switch (action) {
      case 'addTable':
        return addNewTable(p.name);
      case 'addEnum':
        addNewEnum();
        return true;
      case 'openComposer':
        openComposerModal(p.prefill);
        return true;
      case 'openFKWizard':
        populateFKModalSelects(p.fromTable || '', p.fromColumn || '', p.toTable || '', p.toColumn || '');
        return true;
      case 'autoLayout':
        runAutoLayout(true);
        commitMutation(true);
        window.zoomToFit();
        return true;
      case 'formatAndAutoName':
        autoNameConstraintsAndIndexes(state.model);
        commitMutation(true);
        return true;
      case 'setSyntax':
        convertSyntax(p.syntax || payload);
        return true;
      case 'setDialect':
        convertDialect(p.dialect || payload);
        return true;
      case 'setViewOption':
        if (typeof p === 'object') {
          Object.assign(state.viewOptions, p);
          renderAll();
          emitSelectionChanged();
          if (p.routing) scheduleEmitCode(false);
        }
        return true;
      case 'selectTable':
        selectTable(p.key || payload);
        centerOnTable(p.key || payload);
        return true;
      case 'selectRelation':
        state.selectedType = 'relation';
        state.selectedId = p.id || payload;
        renderAll();
        emitSelectionChanged();
        return true;
      case 'updateTable': {
        const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === p.key);
        if (!tbl) return false;
        const oldKey = tableFullKey(tbl.schema, tbl.name);
        if (p.name !== undefined && p.name.trim()) tbl.name = p.name.trim().replace(/\s+/g, '_');
        if (p.schema !== undefined) tbl.schema = p.schema.trim();
        if (p.color !== undefined) tbl.color = p.color;
        if (p.note !== undefined) tbl.note = p.note;
        if (p.group !== undefined) tbl.group = p.group.trim();
        if (p.collapsed !== undefined) tbl.collapsed = Boolean(p.collapsed);
        const newKey = tableFullKey(tbl.schema, tbl.name);
        if (oldKey !== newKey) {
          for (const r of state.model.relations) {
            if (tableFullKey(r.fromSchema, r.fromTable) === oldKey) { r.fromSchema = tbl.schema; r.fromTable = tbl.name; }
            if (tableFullKey(r.toSchema, r.toTable) === oldKey) { r.toSchema = tbl.schema; r.toTable = tbl.name; }
          }
          state.selectedId = newKey;
        }
        commitMutation(true);
        return true;
      }
      case 'addColumn': {
        const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === p.tableKey);
        if (!tbl) return false;
        tbl.columns.push({
          id: makeUniqueId('col'),
          name: (p.name || `col_${tbl.columns.length + 1}`).trim(),
          type: (p.type || mapTypeForDialect('varchar(255)', state.dialect)).trim(),
          pk: Boolean(p.pk),
          notNull: Boolean(p.pk || p.notNull),
          unique: Boolean(p.unique),
          increment: Boolean(p.increment),
          defaultValue: p.defaultValue || '',
          check: '',
          note: p.note || '',
          line: 1
        });
        commitMutation(true);
        return true;
      }
      case 'updateColumn': {
        const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === p.tableKey);
        if (!tbl || !tbl.columns[p.index]) return false;
        const col = tbl.columns[p.index];
        const oldName = col.name;
        if (p.name !== undefined && p.name.trim()) col.name = p.name.trim().replace(/\s+/g, '_');
        if (p.type !== undefined) col.type = p.type.trim() || col.type;
        if (p.pk !== undefined) { col.pk = Boolean(p.pk); if (col.pk) col.notNull = true; }
        if (p.notNull !== undefined) col.notNull = Boolean(p.notNull);
        if (p.unique !== undefined) col.unique = Boolean(p.unique);
        if (p.increment !== undefined) col.increment = Boolean(p.increment);
        if (p.defaultValue !== undefined) col.defaultValue = p.defaultValue;
        if (p.note !== undefined) col.note = p.note;
        if (oldName !== col.name) {
          for (const r of state.model.relations) {
            if (tableFullKey(r.fromSchema, r.fromTable) === p.tableKey) {
              r.fromColumns = r.fromColumns.map((c) => (c.toLowerCase() === oldName.toLowerCase() ? col.name : c));
            }
            if (tableFullKey(r.toSchema, r.toTable) === p.tableKey) {
              r.toColumns = r.toColumns.map((c) => (c.toLowerCase() === oldName.toLowerCase() ? col.name : c));
            }
          }
          for (const ix of tbl.indexes) {
            ix.columns = ix.columns.map((c) => (c.toLowerCase() === oldName.toLowerCase() ? col.name : c));
          }
        }
        commitMutation(true);
        return true;
      }
      case 'deleteColumn': {
        const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === p.tableKey);
        if (!tbl || !tbl.columns[p.index]) return false;
        const removed = tbl.columns.splice(p.index, 1)[0];
        if (removed) {
          state.model.relations = state.model.relations.filter((r) => {
            if (tableFullKey(r.fromSchema, r.fromTable) === p.tableKey && r.fromColumns.some((c) => c.toLowerCase() === removed.name.toLowerCase())) return false;
            if (tableFullKey(r.toSchema, r.toTable) === p.tableKey && r.toColumns.some((c) => c.toLowerCase() === removed.name.toLowerCase())) return false;
            return true;
          });
        }
        commitMutation(true);
        return true;
      }
      case 'moveColumn': {
        const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === p.tableKey);
        if (!tbl) return false;
        const from = p.index;
        const to = from + (p.delta || 0);
        if (from < 0 || to < 0 || from >= tbl.columns.length || to >= tbl.columns.length) return false;
        const [item] = tbl.columns.splice(from, 1);
        tbl.columns.splice(to, 0, item);
        commitMutation(true);
        return true;
      }
      case 'addIndex': {
        const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === p.tableKey);
        if (!tbl || !Array.isArray(p.columns) || p.columns.length === 0) return false;
        tbl.indexes.push({
          id: makeUniqueId('idx'),
          name: (p.name || `${p.unique ? 'uq' : 'idx'}_${tbl.name}_${p.columns.join('_')}`).trim(),
          columns: p.columns,
          unique: Boolean(p.unique),
          type: p.type || 'btree',
          where: '',
          line: 1
        });
        commitMutation(true);
        return true;
      }
      case 'deleteIndex': {
        const tbl = state.model.tables.find((t) => tableFullKey(t.schema, t.name) === p.tableKey);
        if (!tbl || !tbl.indexes[p.index]) return false;
        tbl.indexes.splice(p.index, 1);
        commitMutation(true);
        return true;
      }
      case 'createRelation':
        return createForeignKeyRelationship(p);
      case 'updateRelation': {
        const r = state.model.relations.find((x) => x.id === p.id);
        if (!r) return false;
        if (p.name !== undefined) r.name = p.name.trim();
        if (p.cardinality !== undefined) r.cardinality = p.cardinality;
        if (p.onDelete !== undefined) r.onDelete = p.onDelete;
        if (p.onUpdate !== undefined) r.onUpdate = p.onUpdate;
        commitMutation(true);
        return true;
      }
      case 'deleteSelected':
        deleteSelected();
        return true;
      case 'deleteRelation':
        state.model.relations = state.model.relations.filter((r) => r.id !== p.id);
        if (state.selectedType === 'relation' && state.selectedId === p.id) {
          state.selectedType = 'none'; state.selectedId = '';
        }
        commitMutation(true);
        return true;
      case 'updateEnum': {
        const en = state.model.enums.find((e) => tableFullKey(e.schema, e.name) === p.key);
        if (!en) return false;
        if (p.name !== undefined && p.name.trim()) en.name = p.name.trim().replace(/\s+/g, '_');
        if (Array.isArray(p.values)) en.values = p.values.map((v) => String(v).trim()).filter(Boolean);
        state.selectedId = tableFullKey(en.schema, en.name);
        commitMutation(true);
        return true;
      }
      case 'applyQuickShorthand':
        return applyQuickShorthand(p.text || '', Boolean(p.replace));
      case 'openPlantUMLER': {
        const puml = emitPlantUMLER(state.model);
        postMessage('sqlDDLOpenPlantUMLER', { code: puml, title: 'ER Diagram' });
        return puml;
      }
      case 'fitToView':
        window.zoomToFit();
        return true;
      default:
        return false;
    }
  };

  window.exportPlantUMLER = function () {
    return emitPlantUMLER(state.model);
  };

  window.exportFormattedSQL = function (targetDialect) {
    const copy = cloneModel(state.model);
    autoNameConstraintsAndIndexes(copy);
    return emitSQL(copy, targetDialect || state.dialect, false);
  };

  window.exportFormattedDBML = function () {
    const copy = cloneModel(state.model);
    autoNameConstraintsAndIndexes(copy);
    return emitDBML(copy, false);
  };

  window.setZoomPercent = function (pct) {
    const targetScale = Math.max(0.2, Math.min(3.0, (Number(pct) || 100) / 100));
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
    const pad = 64;
    const availW = Math.max(80, rect.width - pad * 2);
    const availH = Math.max(80, rect.height - pad * 2);
    const nextScale = Math.max(0.22, Math.min(1.4, Math.min(availW / bbox.width, availH / bbox.height)));
    state.scale = nextScale;
    state.panX = (rect.width - bbox.width * nextScale) / 2 - bbox.minX * nextScale;
    state.panY = (rect.height - bbox.height * nextScale) / 2 - bbox.minY * nextScale + 12;
    applyViewportTransform();
    postMessage('zoomChanged', { zoomPercent: Math.round(state.scale * 100) });
  };

  window.setBackdrop = function (mode) {
    const normalized = (mode || 'grid').toLowerCase();
    state.backdrop = normalized;
    document.body.className = 'backdrop-' + normalized;
    renderAll();
  };

  window.exportSQLDDLSVG = async function () {
    const bbox = computeContentBounds();
    const pad = 32;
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
    const groupsClone = groupsLayer.cloneNode(true);
    const relsClone = relationsLayer.cloneNode(true);
    const tablesClone = tablesLayer.cloneNode(true);

    // Strip hover-only ports and + Add column buttons from exported static vector diagram
    tablesClone.querySelectorAll('.erd-port, .erd-add-col-btn').forEach((n) => n.remove());
    relsClone.querySelectorAll('.erd-rel-hit').forEach((n) => n.remove());

    svgClone.appendChild(defsClone);
    svgClone.appendChild(groupsClone);
    svgClone.appendChild(relsClone);
    svgClone.appendChild(tablesClone);

    const serializer = new XMLSerializer();
    const svg = '<?xml version="1.0" encoding="UTF-8"?>\n' + serializer.serializeToString(svgClone);
    return JSON.stringify({ svg, width: vw, height: vh });
  };

  window.rasterizeSQLDDLPNG = async function (targetWidth, targetHeight, backgroundHex) {
    const info = JSON.parse(await window.exportSQLDDLSVG());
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
        reject(new Error('Failed rasterizing SQL ER diagram SVG to PNG.'));
      };
      img.src = svgURI;
    });
  };

  // Self-test inspection hook
  window.sqlDDLInspectState = function () {
    const bbox = computeContentBounds();
    return JSON.stringify({
      hasSVG: !!document.querySelector('#erd-layer-tables > g'),
      syntax: state.syntax,
      dialect: state.dialect,
      tableCount: state.model.tables.length,
      relationCount: state.model.relations.length,
      enumCount: state.model.enums.length,
      selectedType: state.selectedType,
      selectedId: state.selectedId,
      width: Math.round(bbox.width),
      height: Math.round(bbox.height)
    });
  };

  // Init
  applyViewportTransform();
})();
