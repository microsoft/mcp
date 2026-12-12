// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Areas.Server.McpApps;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.BusinessCase;

/// <summary>
/// POC: MCP Apps card for the business case status tool (also used, in inventory mode, by <see cref="Inventory.InventorySummaryWidget"/>). It renders the status result it is shown with and does not track the
/// business case itself: the agent waits for the business case and then calls the status tool once, so the card appears together
/// with the agent's summary. Once the business case succeeds it renders the ROI
/// report ('report', the ROI.md Markdown) like an editor's Markdown preview (headings, tables, lists, code), with buttons to
/// open the full (side panel) view and download the report. It never posts chat messages. When <see cref="FetchesReport"/> is true the
/// card reads ROI.md from its SAS URL ('result') in the browser (needs storage CORS GET for the host's widget origin) and the server
/// returns only links; otherwise the report comes in the tool result ('report'). Everything is escaped
/// before rendering and only http(s) links are kept.
/// </summary>
internal static class BusinessCaseReportWidget
{
    internal const string ResourceUri = "ui://azurecatalyst/business-case-report-v13.html";

    internal const string Title = "Azure Catalyst · Business case";

    /// <summary>Set to 'false' to turn the card off.</summary>
    internal const string EnabledSetting = "AZMIGRATE_REPORT_WIDGET_ENABLED";

    internal static bool IsEnabled =>
        !string.Equals(Environment.GetEnvironmentVariable(EnabledSetting)?.Trim(), "false", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Comma-separated storage origins (e.g. https://acct.blob.core.windows.net) the card may read the report from; when unset, the
    /// inventory upload widget's origins (<see cref="Inventory.InventoryUploadWidget.DomainsSetting"/>) are used.
    /// </summary>
    internal const string DomainsSetting = "AZMIGRATE_REPORT_WIDGET_DOMAINS";

    internal static IReadOnlyList<string> ConnectDomains
    {
        get
        {
            string[] domains = (Environment.GetEnvironmentVariable(DomainsSetting) ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return domains.Length > 0 ? domains : Inventory.InventoryUploadWidget.ConnectDomains;
        }
    }

    /// <summary>True when the card is enabled and may connect to storage, so it reads ROI.md itself in the browser.</summary>
    internal static bool FetchesReport => IsEnabled && ConnectDomains.Count > 0;

    /// <summary>Registers the card for the given command (the business case create or status command) when enabled.</summary>
    internal static void Register(string commandId)
    {
        if (IsEnabled)
        {
            McpAppRegistry.Register(commandId, new McpAppWidget(ResourceUri, "Azure Catalyst business case report", Html, FetchesReport ? ConnectDomains : [], Title));
        }
    }

    internal const string Html = """
        <!doctype html>
        <html>
        <head><meta charset="utf-8"><title>Azure Catalyst · Business case</title>
        <style>
        :root{color-scheme:light dark;--fg:#1f2328;--muted:#59636e;--border:#d1d9e0;--bg:#fff;--alt:#f6f8fa;--code:#eff1f3;--link:#0969da;--ok:#1a7f37;--err:#d1242f}
        @media (prefers-color-scheme: dark){:root{--fg:#e6edf3;--muted:#9198a1;--border:#3d444d;--bg:#0d1117;--alt:#151b23;--code:#262c36;--link:#4493f8;--ok:#3fb950;--err:#f85149}}
        html,body{margin:0;background:var(--bg);color:var(--fg)}
        body{font:14px/1.5 -apple-system,"Segoe UI","Noto Sans",Helvetica,Arial,sans-serif}
        .bar{display:flex;align-items:center;gap:8px;padding:8px 12px;border-bottom:1px solid var(--border);position:sticky;top:0;background:var(--bg);z-index:1}
        .bar .title{font-weight:600;flex:1;min-width:0;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
        .bar .sub{color:var(--muted);font-weight:400;margin-left:6px}
        button{font:inherit;font-size:12px;padding:3px 10px;border:1px solid var(--border);border-radius:6px;background:var(--alt);color:var(--fg);cursor:pointer}
        button:hover{border-color:var(--muted)}
        button.primary{background:#0078D4;border-color:#0078D4;color:#fff;font-weight:600}
        button.primary:hover{background:#106EBE;border-color:#106EBE}
        .state{padding:10px 12px;color:var(--muted)}.state.ok{color:var(--ok)}.state.err{color:var(--err)}
        #doc{padding:4px 20px 16px;overflow:auto}
        #doc.collapsed{max-height:520px}
        body.fullscreen #doc{max-height:none}
        body.fullscreen .more{display:none !important}
        .more{display:none;padding:6px 12px;border-top:1px solid var(--border);text-align:center}
        .markdown h1,.markdown h2{padding-bottom:.3em;border-bottom:1px solid var(--border)}
        .markdown h1{font-size:1.8em;margin:.6em 0 .5em}.markdown h2{font-size:1.4em;margin:1.2em 0 .6em}
        .markdown h3{font-size:1.15em;margin:1.1em 0 .5em}.markdown h4,.markdown h5,.markdown h6{font-size:1em;margin:1em 0 .4em}
        .markdown p,.markdown ul,.markdown ol,.markdown blockquote,.markdown pre,.markdown .tw{margin:0 0 12px}
        .markdown ul,.markdown ol{padding-left:2em}.markdown li+li{margin-top:.2em}
        .markdown code{font:12px/1.4 ui-monospace,SFMono-Regular,Consolas,"Liberation Mono",monospace;background:var(--code);padding:.15em .35em;border-radius:5px}
        .markdown pre{background:var(--alt);padding:12px;border-radius:6px;overflow:auto}.markdown pre code{background:none;padding:0}
        .markdown blockquote{padding:0 1em;color:var(--muted);border-left:.25em solid var(--border)}
        .markdown hr{border:0;height:2px;background:var(--border);margin:20px 0}
        .markdown a{color:var(--link);text-decoration:none}.markdown a:hover{text-decoration:underline}
        .markdown .tw{overflow-x:auto}
        .markdown table{border-collapse:collapse;font-size:13px}
        .markdown th,.markdown td{border:1px solid var(--border);padding:5px 12px;vertical-align:top}
        .markdown th{font-weight:600;background:var(--alt)}
        .markdown tr:nth-child(2n) td{background:var(--alt)}
        .markdown .html table{border:0}.markdown .html td{border:0;padding:4px;background:none !important}.markdown .html svg{max-width:100%;height:auto}
        .markdown td.num{text-align:right;font-variant-numeric:tabular-nums;white-space:nowrap}
        </style>
        </head>
        <body>
        <div class="bar"><span class="title" id="title">Business case<span class="sub" id="sub"></span></span>
          <button id="full" class="primary" style="display:none">&#10530; View full ROI report</button>
          <button id="open" style="display:none">Download ROI.md</button>
          <button id="zip" style="display:none">&#11015; Download artifacts</button></div>
        <div class="state" id="state">Waiting for the business case...</div>
        <div id="doc" class="markdown collapsed"></div>
        <div class="more" id="more"><button id="toggle">Show full report</button></div>
        <script>
        (function () {
          var el = function (id) { return document.getElementById(id); };
          var MODE = 'businesscase';
          var ctx = { report: null, link: null, zip: null };
          function size() {
            var h = Math.ceil(document.body.getBoundingClientRect().height) + 4;
            window.parent.postMessage({ jsonrpc: '2.0', method: 'ui/notifications/size-changed', params: { width: document.documentElement.scrollWidth, height: h } }, '*');
          }
          var nextId = 1, pending = {};
          function send(method, params, timeoutMs) {
            var id = nextId++;
            window.parent.postMessage({ jsonrpc: '2.0', id: id, method: method, params: params }, '*');
            return new Promise(function (resolve, reject) {
              pending[id] = { resolve: resolve, reject: reject };
              setTimeout(function () { if (pending[id]) { delete pending[id]; reject(new Error('timeout ' + method)); } }, timeoutMs || 10000);
            });
          }

          // ---- Markdown (CommonMark/GFM subset): escape first, then add only known markup. ----
          function esc(s) { return s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;'); }
          function inline(s) {
            var codes = [];
            s = s.replace(/`([^`]+)`/g, function (_, c) { codes.push(c); return '\u0000' + (codes.length - 1) + '\u0000'; });
            s = esc(s)
              .replace(/\[([^\]]+)\]\((https?:\/\/[^\s)]+)\)/g, '<a href="$2" data-link="1">$1</a>')
              .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>').replace(/__([^_]+)__/g, '<strong>$1</strong>')
              .replace(/(^|[^*])\*([^*\s][^*]*)\*/g, '$1<em>$2</em>').replace(/(^|\W)_([^_\s][^_]*)_(?=\W|$)/g, '$1<em>$2</em>');
            return s.replace(/\u0000(\d+)\u0000/g, function (_, i) { return '<code>' + esc(codes[+i]) + '</code>'; });
          }
          function cells(line) {
            var t = line.trim(); if (t.charAt(0) === '|') { t = t.slice(1); } if (t.charAt(t.length - 1) === '|') { t = t.slice(0, -1); }
            return t.split(/(?<!\\)\|/).map(function (c) { return c.trim().replace(/\\\|/g, '|'); });
          }
          var isSep = function (l) { return /^\s*\|?\s*:?-{3,}:?\s*(\|\s*:?-{3,}:?\s*)*\|?\s*$/.test(l); };
          var isNum = function (s) { return /^[-+]?[\d,]*\.?\d+%?$/.test(s); };
          function table(lines) {
            var head = cells(lines[0]), align = cells(lines[1]).map(function (a) {
              return /^:-+:$/.test(a) ? 'center' : /-:$/.test(a) ? 'right' : /^:-/.test(a) ? 'left' : '';
            });
            var h = '<div class="tw"><table><thead><tr>' + head.map(function (c, i) {
              return '<th' + (align[i] ? ' style="text-align:' + align[i] + '"' : '') + '>' + inline(c) + '</th>';
            }).join('') + '</tr></thead><tbody>';
            lines.slice(2).forEach(function (l) {
              h += '<tr>' + cells(l).map(function (c, i) {
                var st = align[i] ? ' style="text-align:' + align[i] + '"' : '';
                return '<td' + (isNum(c) && !align[i] ? ' class="num"' : '') + st + '>' + inline(c) + '</td>';
              }).join('') + '</tr>';
            });
            return h + '</tbody></table></div>';
          }
          function list(lines) {
            var html = '', stack = [];
            lines.forEach(function (l) {
              var m = /^(\s*)([-*+]|\d+[.)])\s+(.*)$/.exec(l);
              if (!m) { html += ' ' + inline(l.trim()); return; }
              var ind = m[1].replace(/\t/g, '    ').length, tag = /\d/.test(m[2]) ? 'ol' : 'ul';
              while (stack.length && ind < stack[stack.length - 1].ind) { html += '</li></' + stack.pop().tag + '>'; }
              if (!stack.length || ind > stack[stack.length - 1].ind) { html += '<' + tag + '>'; stack.push({ ind: ind, tag: tag }); }
              else { html += '</li>'; }
              html += '<li>' + inline(m[3]);
            });
            while (stack.length) { html += '</li></' + stack.pop().tag + '>'; }
            return html;
          }
          // Reports embed charts as raw HTML (a table of inline SVG charts). Only table and SVG drawing elements with
          // presentation attributes are kept; scripts, links, event handlers, foreign content and url() values are dropped.
          var SAFE_TAGS = { table: 1, thead: 1, tbody: 1, tr: 1, td: 1, th: 1, div: 1, span: 1, br: 1, svg: 1, g: 1, rect: 1, path: 1,
            text: 1, tspan: 1, circle: 1, ellipse: 1, line: 1, polyline: 1, polygon: 1, title: 1 };
          var SAFE_ATTRS = { id: 1, width: 1, height: 1, x: 1, y: 1, x1: 1, y1: 1, x2: 1, y2: 1, cx: 1, cy: 1, r: 1, rx: 1, ry: 1, d: 1,
            points: 1, fill: 1, stroke: 1, 'stroke-width': 1, 'fill-opacity': 1, 'stroke-opacity': 1, opacity: 1, 'text-anchor': 1,
            'dominant-baseline': 1, 'font-size': 1, 'font-weight': 1, 'font-family': 1, viewbox: 1, xmlns: 1, transform: 1, style: 1,
            colspan: 1, rowspan: 1, align: 1, valign: 1 };
          function cleanHtml(html) {
            var doc = new DOMParser().parseFromString('<body>' + html + '</body>', 'text/html');
            (function walk(n) {
              Array.prototype.slice.call(n.childNodes).forEach(function (c) {
                if (c.nodeType === 3) { return; }
                if (c.nodeType !== 1 || !SAFE_TAGS[c.localName.toLowerCase()]) { n.removeChild(c); return; }
                Array.prototype.slice.call(c.attributes).forEach(function (a) {
                  if (!SAFE_ATTRS[a.name.toLowerCase()] || /url\s*\(|expression|javascript:|@import|behavior/i.test(a.value)) { c.removeAttribute(a.name); }
                });
                walk(c);
              });
            })(doc.body);
            return doc.body.innerHTML;
          }
          var isHtmlStart = function (l) { return /^\s*<(table|svg|div)\b/i.test(l); };
          var isAnchor = function (l) { return /^\s*<a\s+(id|name)="[^"]*"\s*>\s*<\/a>\s*$/i.test(l); };
          function markdown(text) {
            var L = String(text).replace(/\r\n?/g, '\n').split('\n'), out = '', i = 0;
            var isList = function (l) { return /^\s*([-*+]|\d+[.)])\s+/.test(l); };
            var isBlockStart = function (l, n) {
              return /^\s*(#{1,6}\s|```|>|(\*\s*){3,}$|(-\s*){3,}$)/.test(l) || isList(l) || isHtmlStart(l) || isAnchor(l) || (l.indexOf('|') >= 0 && n !== undefined && isSep(n));
            };
            while (i < L.length) {
              var l = L[i];
              if (!l.trim()) { i++; continue; }
              var m;
              // The server's own charts section (inline-styled HTML it generates with escaped values) is shown as is.
              if (l.trim() === '<!-- azure-catalyst:visuals -->') {
                var v = []; i++;
                while (i < L.length && L[i].trim() !== '<!-- /azure-catalyst:visuals -->') { v.push(L[i++]); }
                i++; out += v.join('\n'); continue;
              }
              if (isAnchor(l)) { i++; continue; }
              if (isHtmlStart(l)) {
                // The block ends where its first tag closes; tags of the same name nest (an SVG inside an SVG), so depth is counted.
                var tag = /^\s*<(\w+)/.exec(l)[1].toLowerCase(), tok = new RegExp('<(\\/?)' + tag + '\\b[^>]*?(\\/?)>', 'gi'), h = [], depth = 0, rest = '';
                while (i < L.length) {
                  var line = L[i++], t, end = -1;
                  tok.lastIndex = 0;
                  while ((t = tok.exec(line))) {
                    if (t[1]) { depth--; } else if (!t[2]) { depth++; }
                    if (depth <= 0) { end = tok.lastIndex; break; }
                  }
                  if (end >= 0) { h.push(line.slice(0, end)); rest = line.slice(end).trim(); break; }
                  h.push(line);
                }
                // Text after the block on its closing line (an icon followed by a label) is Markdown, shown beside the icon.
                out += rest
                  ? '<p><span class="html">' + cleanHtml(h.join('\n')) + '</span> ' + inline(rest) + '</p>'
                  : '<div class="tw html">' + cleanHtml(h.join('\n')) + '</div>';
                continue;
              }
              if (/^\s*```/.test(l)) {
                var code = []; i++;
                while (i < L.length && !/^\s*```/.test(L[i])) { code.push(L[i++]); }
                i++; out += '<pre><code>' + esc(code.join('\n')) + '</code></pre>'; continue;
              }
              if ((m = /^\s*(#{1,6})\s+(.*?)\s*#*\s*$/.exec(l))) { out += '<h' + m[1].length + '>' + inline(m[2]) + '</h' + m[1].length + '>'; i++; continue; }
              if (/^\s*((\*\s*){3,}|(-\s*){3,}|(_\s*){3,})$/.test(l)) { out += '<hr>'; i++; continue; }
              if (l.indexOf('|') >= 0 && i + 1 < L.length && isSep(L[i + 1])) {
                var t = [l, L[i + 1]]; i += 2;
                while (i < L.length && L[i].trim() && L[i].indexOf('|') >= 0) { t.push(L[i++]); }
                out += table(t); continue;
              }
              if (/^\s*>/.test(l)) {
                var q = [];
                while (i < L.length && /^\s*>/.test(L[i])) { q.push(L[i++].replace(/^\s*>\s?/, '')); }
                out += '<blockquote>' + markdown(q.join('\n')) + '</blockquote>'; continue;
              }
              if (isList(l)) {
                var items = [];
                while (i < L.length && L[i].trim() && (isList(L[i]) || /^\s+\S/.test(L[i]) || !isBlockStart(L[i], L[i + 1]))) { items.push(L[i++]); }
                out += list(items); continue;
              }
              var p = [];
              while (i < L.length && L[i].trim() && !isBlockStart(L[i], L[i + 1])) { p.push(L[i++].trim()); }
              if (!p.length) { p.push(L[i++].trim()); }
              out += '<p>' + inline(p.join(' ')) + '</p>';
            }
            return out;
          }

          // ---- Tool result ----
          function findResult(node, depth) {
            if (depth > 8 || node === null || node === undefined) { return null; }
            if (typeof node === 'string') {
              var s = node.trim();
              if (s.charAt(0) === '{' || s.charAt(0) === '[') { try { return findResult(JSON.parse(s), depth + 1); } catch (e) { return null; } }
              return null;
            }
            if (typeof node !== 'object') { return null; }
            if ('totalStages' in node || ('success' in node && ('report' in node || 'status' in node || 'error' in node))) { return node; }
            for (var k in node) { var r = findResult(node[k], depth + 1); if (r) { return r; } }
            return null;
          }
          function state(text, cls) { var s = el('state'); s.textContent = text; s.className = 'state ' + (cls || ''); s.style.display = text ? '' : 'none'; }
          var stageText = { Assessment: 'sizing for Azure', HeterogeneousAssessment: 'estimating costs', RoiSummary: 'creating the ROI summary', HaSkill: 'creating the ROI summary' };
          function renderInventory(r) {
            el('title').firstChild.textContent = 'Inventory summary';
            if (r.success === false) { state(r.error || 'The inventory status could not be read.', 'err'); size(); return; }
            if (r.status === 'Succeeded' && r.result) {
              ctx.report = r.result;
              state('');
              el('doc').innerHTML = markdown(r.result);
              el('toggle').textContent = 'Show full summary';
              el('more').style.display = el('doc').scrollHeight > el('doc').clientHeight + 4 ? 'block' : 'none';
            } else if (r.status === 'Succeeded') {
              state('The inventory is ready.', 'ok');
            } else if (r.isCompleted) {
              state('The inventory did not complete' + (r.errorMessage ? ': ' + r.errorMessage : '.'), 'err');
            } else {
              state('Building your inventory... Copilot posts the result in the chat when it is ready.', '');
            }
            size();
          }
          function showReport(text) {
            ctx.report = text;
            el('title').firstChild.textContent = 'ROI report';
            state('');
            el('doc').innerHTML = markdown(text);
            el('full').style.display = '';
            el('open').style.display = ctx.link ? '' : 'none';
            el('more').style.display = el('doc').scrollHeight > el('doc').clientHeight + 4 ? 'block' : 'none';
            size();
          }
          // Reads ROI.md from its SAS URL in the browser (storage CORS must allow GET from the widget origin). A failure, a ZIP or an
          // oversized file falls back to the download button.
          var MAX_REPORT = 800000;
          function fetchReport(url) {
            var failed = function () {
              state('The ROI report could not be shown here. Use Download ROI.md to open it.', 'err'); size();
            };
            fetch(url, { method: 'GET', credentials: 'omit', cache: 'no-store' }).then(function (res) {
              if (!res.ok) { throw new Error('HTTP ' + res.status); }
              var len = +(res.headers.get('content-length') || 0);
              if (len > MAX_REPORT) { throw new Error('too large'); }
              return res.text();
            }).then(function (text) {
              if (!text || text.length > MAX_REPORT || text.slice(0, 4) === 'PK\u0003\u0004') { throw new Error('not markdown'); }
              if (ctx.link === url) { showReport(text); }
            }).catch(failed);
          }
          var assessText = { Assessment: 'sizing servers and SQL for Azure', Evaluation: 'estimating costs', Report: 'building the report' };
          function renderAssessment(r) {
            el('title').firstChild.textContent = 'Azure cost estimate';
            if (r.success === false) { state(r.error || 'The Azure cost estimate request was not valid.', 'err'); size(); return; }
            if (r.status === 'Succeeded') {
              ctx.link = /^https:\/\//.test(r.documentsUri || '') ? r.documentsUri : null;
              ctx.zip = /^https:\/\//.test(r.excelUri || '') ? r.excelUri : null;
              el('open').style.display = ctx.link ? '' : 'none';
              el('zip').style.display = ctx.zip ? '' : 'none';
            }
            if (r.status === 'Succeeded' && r.report) {
              ctx.report = r.report;
              state('');
              el('doc').innerHTML = markdown(r.report);
              el('full').style.display = '';
              el('more').style.display = el('doc').scrollHeight > el('doc').clientHeight + 4 ? 'block' : 'none';
            } else if (r.status === 'Succeeded') {
              state('The Azure cost estimate is ready. Use the downloads above.', 'ok');
            } else if (r.status === 'Failed') {
              state('The Azure cost estimate failed' + (r.errorMessage ? ': ' + r.errorMessage : '.'), 'err');
            } else {
              state('Stage ' + (r.stageNumber || 1) + ' of ' + (r.totalStages || 3) + ': ' + (assessText[r.stage] || 'running') + '... Copilot posts the result in the chat when it is ready.', '');
            }
            size();
          }
          function render(r) {
            if (MODE === 'inventory') { renderInventory(r); return; }
            if (MODE === 'assessment') { renderAssessment(r); return; }
            if (r.success === false) { state(r.error || 'The business case request was not valid.', 'err'); size(); return; }
            if (r.status === 'Succeeded') {
              ctx.zip = /^https:\/\//.test(r.artifacts || '') ? r.artifacts : null;
              el('zip').style.display = ctx.zip ? '' : 'none';
            }
            if (r.status === 'Succeeded' && r.report) {
              ctx.link = /^https:\/\//.test(r.result || '') ? r.result : null;
              showReport(r.report);
            } else if (r.status === 'Succeeded' && /^https:\/\//.test(r.result || '')) {
              ctx.link = r.result;
              el('title').firstChild.textContent = 'ROI report';
              el('open').style.display = '';
              state('Loading the ROI report...', '');
              fetchReport(r.result);
            } else if (r.status === 'Succeeded') {
              state('The business case is ready. Ask Copilot in the chat for the report link.', 'ok');
            } else if (r.status === 'Failed') {
              state('The business case failed' + (r.errorMessage ? ': ' + r.errorMessage : '.'), 'err');
            } else {
              var n = r.stageNumber || 1;
              state('Stage ' + n + ' of ' + (r.totalStages || 3) + ': ' + (stageText[r.stage] || 'running') + '... Copilot posts the result in the chat when it is ready.', '');
            }
            size();
          }

          // The card only renders the status result it is shown with; it does not track the business case itself. The agent waits
          // for the business case and then calls the status tool once, so the card and the agent's reply always agree.
          function onToolResult(params) {
            var r = findResult(params, 0);
            if (!r) { size(); return; }
            render(r);
          }
          window.addEventListener('message', function (e) {
            var m = e.data;
            if (!m || m.jsonrpc !== '2.0') { return; }
            if (m.method) {
              if (m.method === 'ui/notifications/tool-result') { onToolResult(m.params); }
              if (m.method === 'ui/notifications/host-context-changed' && m.params) { applyHostContext(m.params); }
              if (m.id !== undefined) { window.parent.postMessage({ jsonrpc: '2.0', id: m.id, result: {} }, '*'); }
            } else if (m.id !== undefined && pending[m.id]) {
              var p = pending[m.id]; delete pending[m.id];
              if (m.error) { p.reject(new Error(JSON.stringify(m.error))); } else { p.resolve(m.result); }
            }
          });
          // Sandboxed frames cannot navigate, so links go through the host; window.open is the fallback.
          function openLink(url) { send('ui/open-link', { url: url }).catch(function () { window.open(url, '_blank', 'noopener'); }); }
          el('open').addEventListener('click', function () { if (ctx.link) { openLink(ctx.link); } });
          el('zip').addEventListener('click', function () { if (ctx.zip) { openLink(ctx.zip); } });
          el('doc').addEventListener('click', function (e) {
            var a = e.target.closest && e.target.closest('a[data-link]');
            if (a) { e.preventDefault(); openLink(a.getAttribute('href')); }
          });
          el('toggle').addEventListener('click', function () {
            var d = el('doc'); d.classList.toggle('collapsed');
            var what = MODE === 'inventory' ? 'summary' : 'report';
            el('toggle').textContent = d.classList.contains('collapsed') ? 'Show full ' + what : 'Collapse ' + what;
            size();
          });
          // Full view: ask the host for its fullscreen display mode (MCP Apps); hosts without it get the full report inline.
          var displayMode = 'inline';
          function setMode(mode) {
            displayMode = mode === 'fullscreen' ? 'fullscreen' : 'inline';
            document.body.classList.toggle('fullscreen', displayMode === 'fullscreen');
            el('full').textContent = displayMode === 'fullscreen' ? 'Exit full view' : (MODE === 'businesscase' ? '\u2922 View full ROI report' : '\u2922 View full report');
            size();
          }
          function applyHostContext(hc) {
            if (hc && hc.displayMode) { setMode(hc.displayMode); }
          }
          function expandInline() {
            el('doc').classList.remove('collapsed'); el('toggle').textContent = 'Collapse report'; size();
          }
          el('full').addEventListener('click', function () {
            var want = displayMode === 'fullscreen' ? 'inline' : 'fullscreen';
            send('ui/request-display-mode', { mode: want }, 5000).then(function (res) {
              var got = res && res.mode;
              if (got) { setMode(got); }
              if (want === 'fullscreen' && got !== 'fullscreen') { expandInline(); }
            }, function () { if (want === 'fullscreen') { expandInline(); } });
          });
          send('ui/initialize', {
            appInfo: { name: 'Azure Catalyst · Business case', version: '0.4.0' },
            appCapabilities: { availableDisplayModes: ['inline', 'fullscreen'] }, protocolVersion: '2025-06-18'
          }, 8000)
            .then(function (res) {
              if (res && res.hostContext) { applyHostContext(res.hostContext); }
              window.parent.postMessage({ jsonrpc: '2.0', method: 'ui/notifications/initialized', params: {} }, '*');
            }, function () { })
            .then(size);
        })();
        </script>
        </body>
        </html>
        """;
}
