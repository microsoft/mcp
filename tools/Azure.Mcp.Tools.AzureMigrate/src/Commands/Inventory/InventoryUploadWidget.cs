// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Areas.Server.McpApps;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: MCP Apps upload widget for the inventory upload tool. Card first: the agent's upload call returns 'awaitingFile' without
/// starting anything, so the panel shows the file picker and the agent ends its turn. When the user chooses a file, the panel calls
/// the upload tool with 'start' true, which starts the Discovery Service import and returns the write-only SAS URL in
/// 'uploadCommand'; the panel PUTs the file straight to blob storage from the browser (needs storage CORS for the host's widget
/// origin), registers the upload with the wait tool, and tracks the inventory in the card with single status checks. It never posts
/// to the chat: when the inventory finishes it passes the result to the agent with 'ui/update-model-context'.
/// Enabled only when <see cref="DomainsSetting"/> lists the storage origins the widget may connect to.
/// </summary>
internal static class InventoryUploadWidget
{
    internal const string ResourceUri = "ui://azuremigrate/inventory-upload-v16.html";

    /// <summary>Comma-separated origins (e.g. https://acct.blob.core.windows.net) the widget may connect to.</summary>
    internal const string DomainsSetting = "AZMIGRATE_INVENTORY_WIDGET_DOMAINS";

    internal static IReadOnlyList<string> ConnectDomains =>
        (Environment.GetEnvironmentVariable(DomainsSetting) ?? string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    internal static bool IsEnabled => ConnectDomains.Count > 0;

    /// <summary>Registers the widget for the create command when enabled.</summary>
    internal static void Register(string commandId)
    {
        if (IsEnabled)
        {
            McpAppRegistry.Register(commandId, new McpAppWidget(ResourceUri, "Azure Catalyst inventory upload", Html, ConnectDomains, "Azure Catalyst · Upload inventory"));
        }
    }

    internal const string Html = """
        <!doctype html>
        <html>
        <head><meta charset="utf-8"><title>Azure Catalyst · Upload inventory</title>
        <style>
        *{box-sizing:border-box}
        :root{color-scheme:light;--fg:#242424;--fg2:#616161;--fg3:#424242;--card:#fff;--line:#e0e0e0;--line2:#f0f0f0;--dash:#c7c7c7;--well:#fafafa;--hover:#f5f5f5;--hot:#ebf3fc;--chip:#f0f0f0;--brand:#0f6cbd;--brand-hover:#115ea3;--brand-fg:#0f6cbd;--on-brand:#fff;--off-bg:#e0e0e0;--off-fg:#a0a0a0;--ok:#0e700e;--err:#b10e1c;--err-bg:#fdf3f4;--err-line:#eeacb2;--sheet:#107c41;--zip:#c19c00;--doc:#616161;--shadow:0 2px 4px rgba(0,0,0,.04),0 0 2px rgba(0,0,0,.08)}
        :root[data-theme=dark]{color-scheme:dark;--fg:#fff;--fg2:#adadad;--fg3:#d6d6d6;--card:#292929;--line:#3d3d3d;--line2:#333;--dash:#5c5c5c;--well:#242424;--hover:#333;--hot:#082338;--chip:#3d3d3d;--brand:#115ea3;--brand-hover:#0f6cbd;--brand-fg:#479ef5;--on-brand:#fff;--off-bg:#3d3d3d;--off-fg:#707070;--ok:#54b054;--err:#dc626d;--err-bg:#2c1214;--err-line:#6e0811;--sheet:#54b054;--zip:#fde300;--doc:#adadad;--shadow:0 2px 4px rgba(0,0,0,.28),0 0 2px rgba(0,0,0,.24)}
        @media (prefers-color-scheme:dark){:root:not([data-theme]){color-scheme:dark;--fg:#fff;--fg2:#adadad;--fg3:#d6d6d6;--card:#292929;--line:#3d3d3d;--line2:#333;--dash:#5c5c5c;--well:#242424;--hover:#333;--hot:#082338;--chip:#3d3d3d;--brand:#115ea3;--brand-hover:#0f6cbd;--brand-fg:#479ef5;--on-brand:#fff;--off-bg:#3d3d3d;--off-fg:#707070;--ok:#54b054;--err:#dc626d;--err-bg:#2c1214;--err-line:#6e0811;--sheet:#54b054;--zip:#fde300;--doc:#adadad;--shadow:0 2px 4px rgba(0,0,0,.28),0 0 2px rgba(0,0,0,.24)}}
        body{font:13px/1.4 'Segoe UI',-apple-system,sans-serif;margin:4px;color:var(--fg);background:transparent}
        .card{border:1px solid var(--line);border-radius:12px;background:var(--card);padding:16px;box-shadow:var(--shadow)}
        .head{display:flex;gap:12px;align-items:flex-start}
        .logo{flex:none;width:36px;height:36px;border-radius:8px;background:linear-gradient(135deg,#0078d4,#5c2d91);display:flex;align-items:center;justify-content:center}
        .title{font-weight:600;font-size:15px;line-height:20px}
        .muted{color:var(--fg2)}
        .ok{color:var(--ok)}.err{color:var(--err)}
        .brand{color:var(--brand-fg)}
        #hint{margin-top:4px;font-size:12px;line-height:16px}
        .drop{margin-top:12px;border:1.5px dashed var(--dash);border-radius:8px;padding:20px 12px;text-align:center;background:var(--well);cursor:pointer;transition:border-color .15s,background .15s}
        .drop:hover,.drop:focus{border-color:var(--brand-fg);outline:none}
        .drop.over{border-color:var(--brand-fg);border-style:solid;background:var(--hot)}
        .drop.busy{cursor:default;opacity:.55;pointer-events:none}
        .drop .cloud{width:40px;height:40px;border-radius:50%;background:var(--hot);color:var(--brand-fg);display:inline-grid;place-items:center}
        .drop .lead{font-weight:600;margin-top:8px}
        .drop button{font:inherit;font-weight:600;padding:6px 16px;margin-top:10px;border:1px solid var(--brand);border-radius:4px;background:var(--brand);color:var(--on-brand);cursor:pointer}
        .drop button:focus-visible,.act:focus-visible,a.name:focus-visible{outline:2px solid var(--brand-fg);outline-offset:2px}
        .drop button:hover{background:var(--brand-hover);border-color:var(--brand-hover)}
        .drop button:disabled{background:var(--off-bg);border-color:var(--off-bg);color:var(--off-fg);cursor:default}
        .chips{margin-top:12px;display:flex;gap:4px;justify-content:center;flex-wrap:wrap;align-items:center}
        .chip{font-size:11px;font-weight:600;padding:1px 6px;border-radius:4px;background:var(--chip);color:var(--fg3)}
        .file{display:none;margin-top:12px;border:1px solid var(--line);border-radius:6px;padding:10px 12px}
        .frow{display:flex;gap:10px;align-items:center}
        .fname{font-weight:600;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
        .fmeta{margin-left:auto;flex:none;font-variant-numeric:tabular-nums}
        .bar{height:4px;border-radius:2px;background:var(--line);margin-top:8px;overflow:hidden}
        .bar>div{height:100%;width:0;background:var(--brand-fg);transition:width .2s}
        .file.done .bar>div{background:var(--ok)}
        .file.failed .bar>div{background:var(--err)}
        #status{margin-top:6px}
        #status:empty{display:none}
        .wait{display:flex;align-items:center;gap:8px;color:var(--brand-fg);font-weight:600}
        .wait::before{content:'';width:8px;height:8px;border-radius:50%;background:var(--brand-fg);animation:pulse 1.2s ease-in-out infinite}
        @keyframes pulse{0%,100%{opacity:.25;transform:scale(.8)}50%{opacity:1;transform:scale(1.15)}}
        .found{display:none;margin-top:16px;border:1px solid var(--line);border-radius:8px;overflow:hidden}
        .found .fhead{display:flex;flex-wrap:wrap;align-items:center;column-gap:8px;padding:10px 12px;border-bottom:1px solid var(--line2);background:var(--well)}
        .found .fhead svg{flex:none;color:var(--brand-fg)}
        .found .fhead .t{font-weight:600}
        .found .fhead .s{font-size:12px;flex-basis:100%;padding-left:24px}
        .found ul{margin:0;padding:0;list-style:none}
        .found li{display:flex;align-items:flex-start;gap:12px;padding:10px 12px;border-top:1px solid var(--line2);transition:background .12s}
        .found li:first-child{border-top:none}
        .found li[hidden]{display:none}
        .found li:hover{background:var(--hover)}
        .found .ico{flex:none;width:32px;height:32px;position:relative;color:var(--fg2)}
        .found .ico span{position:absolute;left:3px;bottom:4px;font:700 8px/10px 'Segoe UI',sans-serif;padding:0 2px;border-radius:2px;color:var(--card);background:var(--k,var(--doc))}
        .found .mid{flex:1;min-width:0}
        .found .name{display:block;font-weight:600;overflow:hidden;text-overflow:ellipsis;white-space:nowrap;color:var(--fg)}
        .found a.name{color:var(--brand-fg);text-decoration:none;cursor:pointer}
        .found a.name:hover{text-decoration:underline}
        .found li.locked .name{color:var(--fg2)}
        .found .src{font-size:12px;margin-top:1px}
        .found .noacc{display:inline-flex;align-items:center;gap:4px;margin-left:8px;font-size:11px;font-weight:600;padding:1px 8px;border-radius:999px;color:var(--err);background:var(--err-bg);border:1px solid var(--err-line);vertical-align:1px}
        .found .act{flex:none;align-self:center;width:32px;height:32px;border-radius:6px;border:1px solid transparent;background:transparent;color:var(--fg2);display:grid;place-items:center;cursor:pointer}
        .found .act:hover{background:var(--card);border-color:var(--line);color:var(--brand-fg)}
        .found .more{display:block;width:100%;font:inherit;font-weight:600;text-align:left;padding:8px 12px 8px 56px;border:0;border-top:1px solid var(--line2);background:transparent;color:var(--brand-fg);cursor:pointer}
        .found .more:hover{background:var(--hover);text-decoration:underline}
        .found .more:focus-visible{outline:2px solid var(--brand-fg);outline-offset:-2px}
        .foot{margin-top:12px;font-size:12px;display:flex;gap:6px;align-items:center}
        @media (forced-colors:active){
          .card,.found,.found li,.found .fhead,.drop{border-color:CanvasText}
          .logo,.drop .cloud{forced-color-adjust:none;background:Canvas;color:CanvasText;border:1px solid CanvasText}
          .logo svg{stroke:CanvasText}
          .found a.name,.found .more{color:LinkText}
          .found li.locked .name,.muted{color:CanvasText}
          .found .noacc,.chip{border:1px solid CanvasText;color:CanvasText}
          .found .ico span{forced-color-adjust:none;background:CanvasText;color:Canvas}
          .found li:hover,.found li:focus-within{outline:2px solid Highlight;outline-offset:-2px}
          .drop button{border-color:ButtonText}
          .bar>div{forced-color-adjust:none;background:Highlight}
        }
        </style>
        </head>
        <body>
        <div class="card">
        <div class="head">
          <div class="logo" aria-hidden="true"><svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 7h16M4 12h16M4 17h10"/></svg></div>
          <div><div class="title" id="title">Azure Catalyst inventory</div><div class="muted" id="hint">Starting...</div></div>
        </div>
        <div class="found" id="found"><div class="fhead"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="11" cy="11" r="7"/><path d="m20 20-3.5-3.5"/></svg><span class="t">Files found in your chats and email</span><span class="s muted">Download one, then choose it below.</span></div><ul id="foundlist"></ul></div>
        <div class="drop" id="drop" style="display:none" tabindex="0" role="button" aria-label="Choose or drop your inventory file">
          <span class="cloud"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 18a4.5 4.5 0 0 1-.6-8.96A6 6 0 0 1 18 8.5a4 4 0 0 1-.5 9.5"/><path d="M12 12v8M9 15l3-3 3 3"/></svg></span>
          <div class="lead">Drag and drop your file here</div>
          <button type="button" id="pick" disabled>Choose file</button>
          <div class="chips"><span class="chip">CSV</span><span class="chip">XLSX</span><span class="chip">JSON</span><span class="chip">TXT</span><span class="chip">ZIP</span><span class="muted">&nbsp;up to 500 MB</span></div>
          <input type="file" id="file" disabled hidden accept=".zip,.csv,.xlsx,.xls,.json,.txt">
        </div>
        <div class="file" id="filerow">
          <div class="frow">
            <svg class="muted" width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linejoin="round" aria-hidden="true"><path d="M14 3H6v18h12V7z"/><path d="M14 3v4h4"/></svg>
            <span class="fname" id="fname"></span>
            <span class="fmeta muted" id="fmeta"></span>
          </div>
          <div class="bar"><div id="prog"></div></div>
        </div>
        <div id="status"></div>
        <div class="foot muted" id="foot" style="display:none">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/></svg>
          <span>Your file goes straight to secure Azure storage, not through the chat.</span>
        </div>
        </div>
        <script>
        (function () {
          var MAX_BYTES = 500 * 1024 * 1024;
          var ctx = { uploadUrl: null, sessionId: null, operationId: null };
          var el = function (id) { return document.getElementById(id); };
          var fileEl = el('file'), progEl = el('prog'), dropEl = el('drop'), pickEl = el('pick'), rowEl = el('filerow');
          var ALLOWED = /\.(zip|csv|xlsx|xls|json|txt)$/i;
          var busy = false;
          function setProgress(pct) { progEl.style.width = pct + '%'; el('fmeta').textContent = pct + '%'; }
          function sizeText(n) { return n >= 1048576 ? (n / 1048576).toFixed(1) + ' MB' : Math.max(1, Math.round(n / 1024)) + ' KB'; }
          function setReady(ready) {
            busy = !ready;
            fileEl.disabled = !ready; pickEl.disabled = !ready;
            dropEl.className = 'drop' + (ready ? '' : ' busy');
          }
          // documentElement.scrollHeight never drops below the frame's current height, so measure the body's content instead.
          function size() {
            var h = Math.ceil(document.body.getBoundingClientRect().height) + 16;
            window.parent.postMessage({ jsonrpc: '2.0', method: 'ui/notifications/size-changed', params: { width: document.documentElement.scrollWidth, height: h } }, '*');
          }
          function show(id, text, cls) { var e = el(id); e.textContent = text; e.className = cls || ''; size(); }
          // Follow the host's theme; without one, the prefers-color-scheme rule applies.
          function applyTheme(hostContext) {
            var t = hostContext && hostContext.theme;
            if (t === 'dark' || t === 'light') { document.documentElement.setAttribute('data-theme', t); }
          }
          var nextId = 1, pending = {};
          function send(method, params, timeoutMs) {
            var id = nextId++;
            window.parent.postMessage({ jsonrpc: '2.0', id: id, method: method, params: params }, '*');
            return new Promise(function (resolve, reject) {
              pending[id] = { resolve: resolve, reject: reject };
              setTimeout(function () { if (pending[id]) { delete pending[id]; reject(new Error('timeout ' + method)); } }, timeoutMs || 15000);
            });
          }
          // Returns the tool's structured result: the first object with a 'sessionId', parsing JSON text content on the way.
          function findResult(node, depth) {
            if (depth > 8 || node === null || node === undefined) { return null; }
            if (typeof node === 'string') {
              var s = node.trim();
              if (s.charAt(0) === '{' || s.charAt(0) === '[') { try { return findResult(JSON.parse(s), depth + 1); } catch (e) { return null; } }
              return null;
            }
            if (typeof node !== 'object') { return null; }
            // Null fields are omitted, so a text-only result has no 'uploadCommand'; 'success' identifies it.
            if (typeof node.sessionId === 'string' && ('success' in node || 'uploadCommand' in node || 'isCompleted' in node)) { return node; }
            if (node.success === false && 'error' in node) { return node; }
            for (var k in node) { var r = findResult(node[k], depth + 1); if (r) { return r; } }
            return null;
          }
          // Lists the customer files the agent found; text only (no HTML), and only https links.
          function openLink(url) {
            send('ui/open-link', { url: url }).catch(function () { try { window.open(url, '_blank', 'noopener'); } catch (e) { } });
          }
          // Static icon markup only; file names and sources are always set as text.
          var FILE_ICON = '<svg width="32" height="32" viewBox="0 0 32 32" fill="none"><path d="M9 3.5h10l6.5 6.5v17a1.5 1.5 0 0 1-1.5 1.5H9A1.5 1.5 0 0 1 7.5 27V5A1.5 1.5 0 0 1 9 3.5Z" fill="var(--card)" stroke="currentColor"/><path d="M19 3.5V9a1 1 0 0 0 1 1h5.5" stroke="currentColor"/></svg>';
          var LOCK_ICON = '<svg width="10" height="10" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" aria-hidden="true"><rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/></svg>';
          var DOWNLOAD_ICON = '<svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 4v11M7 10l5 5 5-5M5 20h14"/></svg>';
          function renderFound(files) {
            if (!files || !files.length) { return; }
            var list = el('foundlist');
            files.slice(0, 10).forEach(function (f) {
              if (!f || typeof f.name !== 'string') { return; }
              var noAccess = f.noAccess === true;
              var li = document.createElement('li');
              if (noAccess) { li.className = 'locked'; }
              var url = !noAccess && typeof f.url === 'string' && /^https:\/\//i.test(f.url) ? f.url : null;
              var ext = (/\.([a-z0-9]{1,5})$/i.exec(f.name) || [, ''])[1].toLowerCase();
              var ico = document.createElement('div'); ico.className = 'ico'; ico.setAttribute('aria-hidden', 'true');
              ico.style.setProperty('--k', /^(csv|xlsx?)$/.test(ext) ? 'var(--sheet)' : ext === 'zip' ? 'var(--zip)' : 'var(--doc)');
              ico.innerHTML = FILE_ICON;
              if (ext) { var tagExt = document.createElement('span'); tagExt.textContent = ext.toUpperCase(); ico.appendChild(tagExt); }
              li.appendChild(ico);
              var mid = document.createElement('div'); mid.className = 'mid';
              var name = document.createElement(url ? 'a' : 'span');
              name.className = 'name'; name.title = f.name;
              name.appendChild(document.createTextNode(f.name));
              if (url) {
                name.href = url; name.title = 'Open ' + f.name;
                name.addEventListener('click', function (ev) { ev.preventDefault(); openLink(url); });
              }
              if (noAccess) {
                var tag = document.createElement('span'); tag.className = 'noacc'; tag.innerHTML = LOCK_ICON; tag.appendChild(document.createTextNode('No access')); name.appendChild(tag);
              }
              mid.appendChild(name);
              var srcText = typeof f.source === 'string' && f.source ? f.source : '';
              if (noAccess) { srcText = (srcText ? srcText + ' · ' : '') + 'You don\u2019t have access. Request it from the person who shared it.'; }
              if (srcText) {
                var src = document.createElement('div'); src.className = 'src muted'; src.textContent = srcText; mid.appendChild(src);
              }
              li.appendChild(mid);
              if (url) {
                var act = document.createElement('button'); act.type = 'button'; act.className = 'act';
                act.title = 'Open ' + f.name; act.setAttribute('aria-label', 'Open ' + f.name); act.innerHTML = DOWNLOAD_ICON;
                act.addEventListener('click', function () { openLink(url); });
                li.appendChild(act);
              }
              list.appendChild(li);
            });
            // Keep the panel short enough for the host frame: show the top 3 and let the user expand the rest.
            var extra = [].slice.call(list.children, 3);
            if (extra.length) {
              extra.forEach(function (li) { li.hidden = true; });
              var more = document.createElement('button'); more.type = 'button'; more.className = 'more';
              more.textContent = 'Show ' + extra.length + ' more';
              more.addEventListener('click', function () { extra.forEach(function (li) { li.hidden = false; }); more.remove(); size(); });
              el('found').appendChild(more);
            }
            if (list.children.length) { el('found').style.display = 'block'; size(); }
          }
          function onToolResult(params) {
            var r = findResult(params, 0);
            if (!r || ctx.sessionId) { show('status', ''); return; }
            if (!r.success) {
              if (r.failedStep === 'chooseSession') {
                // The chat already asks whether to continue or start new, so the panel collapses instead of repeating it.
                document.body.style.display = 'none';
                window.parent.postMessage({ jsonrpc: '2.0', method: 'ui/notifications/size-changed', params: { width: document.documentElement.scrollWidth, height: 0 } }, '*');
                return;
              }
              // Show the tool's own error when it is a readable sentence; raw service payloads stay in the chat.
              var reason = typeof r.error === 'string' && r.error.length < 300 && !/^\s*[{\[]/.test(r.error) ? r.error : null;
              el('title').textContent = 'Inventory not started';
              show('hint', reason || 'The inventory could not be started. See the chat for details.', 'err');
              return;
            }
            ctx.sessionId = r.sessionId; ctx.operationId = r.operationId || null;
            var m = /"(https:\/\/[^"]+)"\s+--from-to/.exec(r.uploadCommand || '');
            if (!m && r.awaitingFile !== true) {
              // The host renders the panel on every call of the tool, including text-only updates. Show progress, not a file picker.
              el('title').textContent = 'Updating your inventory';
              show('hint', 'Applying your change; nothing needs to be uploaded. Copilot posts the result in the chat when it is done.', 'muted');
              return;
            }
            // Card first: the upload URL normally arrives only after the user chooses the file (see startImport).
            ctx.uploadUrl = m ? m[1] : null;
            el('title').textContent = 'Upload your inventory file';
            renderFound(r.foundFiles);
            if (ctx.uploadUrl) { showPicker(); return; }
            // The host shows the panel again (scrolling back, reloading the chat) by replaying the first result. Ask the server
            // whether this session's file is already in, so the panel does not offer the picker a second time.
            if (wasUploaded()) { showUploaded(); return; }
            show('status', 'Checking your upload...', 'muted');
            send('tools/call', { name: 'azure_catalyst_inventory_upload', arguments: { 'session-id': ctx.sessionId, 'status': true } }, 8000)
              .then(function (res) { var s = findResult(res, 0); if (s && s.uploaded === true) { showUploaded(); } else { showPicker(); } },
                    function () { showPicker(); });
          }
          var INTRO = 'Azure Catalyst uses AI-powered discovery to transform inventory exports from tools such as ServiceNow, Ansible, Dynatrace, RVTools, and similar tools into a migration-ready inventory for modernization insights and recommendations.';
          var UPLOADED_KEY = 'azcat-uploaded:';
          function rememberUploaded() { try { window.sessionStorage.setItem(UPLOADED_KEY + ctx.sessionId, el('fname').textContent || '1'); } catch (e) { } }
          function uploadedName() { try { return window.sessionStorage.getItem(UPLOADED_KEY + ctx.sessionId); } catch (e) { return null; } }
          function wasUploaded() { return !!uploadedName(); }
          function showUploaded() {
            // Same look as right after the upload: the file row marked uploaded, no drop area and no picker.
            var name = uploadedName();
            el('fname').textContent = name && name !== '1' ? name : 'Inventory file';
            rowEl.className = 'file done'; rowEl.style.display = 'block';
            setProgress(100); el('fmeta').textContent = '✓ Uploaded'; el('fmeta').className = 'fmeta ok';
            dropEl.style.display = 'none'; el('foot').style.display = 'none'; el('found').style.display = 'none';
            setReady(false);
            show('hint', INTRO, 'muted');
            show('status', 'Uploaded. Copilot shows the inventory progress in the chat.', 'ok');
          }
          function showPicker() {
            dropEl.style.display = ''; el('foot').style.display = '';
            setReady(true);
            show('hint', INTRO, 'muted');
            show('status', '');
          }
          // Dropping a file outside the area must not make the browser open it in place of the panel.
          ['dragover', 'drop'].forEach(function (n) { window.addEventListener(n, function (ev) { ev.preventDefault(); }); });
          window.addEventListener('message', function (e) {
            var m = e.data;
            if (!m || m.jsonrpc !== '2.0') { return; }
            if (m.method) {
              if (m.method === 'ui/notifications/tool-result') { onToolResult(m.params); }
              if (m.method === 'ui/notifications/host-context-changed') { applyTheme(m.params); }
              if (m.id !== undefined) { window.parent.postMessage({ jsonrpc: '2.0', id: m.id, result: {} }, '*'); }
            } else if (m.id !== undefined && pending[m.id]) {
              var p = pending[m.id]; delete pending[m.id];
              if (m.error) { p.reject(new Error(JSON.stringify(m.error))); } else { p.resolve(m.result); }
            }
          });

          function canPick() { return !!ctx.sessionId && !busy; }
          pickEl.addEventListener('click', function (ev) { ev.stopPropagation(); if (canPick()) { fileEl.click(); } });
          dropEl.addEventListener('click', function () { if (canPick()) { fileEl.click(); } });
          dropEl.addEventListener('keydown', function (ev) {
            if ((ev.key === 'Enter' || ev.key === ' ') && canPick()) { ev.preventDefault(); fileEl.click(); }
          });
          ['dragenter', 'dragover'].forEach(function (n) {
            dropEl.addEventListener(n, function (ev) { ev.preventDefault(); if (canPick()) { dropEl.className = 'drop over'; } });
          });
          dropEl.addEventListener('dragleave', function (ev) { ev.preventDefault(); if (canPick()) { dropEl.className = 'drop'; } });
          dropEl.addEventListener('drop', function (ev) {
            ev.preventDefault();
            if (!canPick()) { return; }
            dropEl.className = 'drop';
            var files = ev.dataTransfer && ev.dataTransfer.files;
            if (!files || !files.length) { return; }
            if (files.length > 1) { show('status', 'Drop one file. Put several files in a ZIP first.', 'err'); return; }
            upload(files[0]);
          });
          fileEl.addEventListener('change', function () {
            var f = fileEl.files && fileEl.files[0];
            fileEl.value = '';
            if (f) { upload(f); }
          });
          function upload(f) {
            if (!ALLOWED.test(f.name)) { show('status', f.name + ' is not a CSV, Excel, JSON, TXT or ZIP file.', 'err'); return; }
            if (f.size === 0) { show('status', f.name + ' is empty.', 'err'); return; }
            if (f.size > MAX_BYTES) { show('status', f.name + ' is larger than 500 MB.', 'err'); return; }
            el('fname').textContent = f.name + ' · ' + sizeText(f.size);
            rowEl.className = 'file'; rowEl.style.display = 'block';
            setProgress(0);
            setReady(false);
            show('status', 'Starting your inventory...', 'wait');
            // Card first: the Discovery Service import starts only now that the user has chosen a file. A retry after a failed
            // upload reuses the URL instead of starting another import.
            (ctx.uploadUrl ? Promise.resolve() : startImport()).then(function () { put(f); }, function (err) {
              setReady(true); rowEl.className = 'file failed';
              show('status', (err && err.userText) || 'The inventory could not be started. Try again, or ask Copilot for the command-line upload.', 'err');
            });
          }
          function startImport() {
            return send('tools/call', { name: 'azure_catalyst_inventory_upload', arguments: { 'session-id': ctx.sessionId, 'start': true } }, 25000)
              .then(function (res) {
                var r = findResult(res, 0);
                var m = r && r.success ? /"(https:\/\/[^"]+)"\s+--from-to/.exec(r.uploadCommand || '') : null;
                if (!m) {
                  var e = new Error('no upload url');
                  if (r && typeof r.error === 'string' && r.error.length < 300 && !/^\s*[{\[]/.test(r.error)) { e.userText = r.error; }
                  throw e;
                }
                ctx.uploadUrl = m[1]; ctx.operationId = r.operationId;
              });
          }
          // Silent hand-off: the host gives this text to the agent on the user's next message. Nothing is posted to the chat.
          function tellModel(textValue) {
            return send('ui/update-model-context', { content: [{ type: 'text', text: textValue }] }, 10000).catch(function () { });
          }
          function put(f) {
            // A single Put Blob straight to the write-only SAS URL, like the portal's CSV import. The file never passes through
            // the MCP server or the chat. This needs a CORS rule on the storage account for the host's widget origin.
            var xhr = new XMLHttpRequest();
            xhr.open('PUT', ctx.uploadUrl);
            xhr.setRequestHeader('x-ms-blob-type', 'BlockBlob');
            xhr.setRequestHeader('content-type', f.type || 'application/octet-stream');
            xhr.upload.onprogress = function (ev) { if (ev.lengthComputable) { setProgress(Math.round(ev.loaded * 100 / ev.total)); } };
            xhr.onload = function () {
              if (xhr.status === 201) {
                setProgress(100); el('fmeta').textContent = '✓ Uploaded'; el('fmeta').className = 'fmeta ok';
                rowEl.className = 'file done'; dropEl.style.display = 'none';
                rememberUploaded();
                show('status', 'Uploaded. Copilot shows the inventory progress in the chat.', 'ok');
                // The agent is already tracking (chained wait); this silent note is a fallback if its turn ended (no chat message).
                tellModel('The user has uploaded their inventory file in the upload panel (sessionId ' + ctx.sessionId +
                  ', operationId ' + ctx.operationId + '). Tracking starts now: call the inventory wait tool with this sessionId and ' +
                  'operationId and text-only true, unless you are already tracking it, and follow its instructions until ' +
                  'the inventory completes; reply in plain text only.');
                // Register the upload with the server: the agent's session-only wait call is waiting for it and then tracks the
                // import in the chat as text. The panel shows no progress of its own.
                send('tools/call', { name: 'azure_catalyst_inventory_wait', arguments: { 'session-id': ctx.sessionId, 'operation-id': ctx.operationId, 'uploaded': true } }, 20000)
                  .catch(function () { });
              } else {
                setReady(true); rowEl.className = 'file failed';
                show('status', 'Upload failed (HTTP ' + xhr.status + '). Try again, or ask for the command-line upload instead.', 'err');
              }
            };
            xhr.onerror = function () {
              setReady(true); rowEl.className = 'file failed';
              show('status', 'Upload was blocked by the browser (network or CORS). Ask for the command-line upload instead.', 'err');
            };
            show('status', 'Uploading your file...', 'wait');
            xhr.send(f);
          }

          show('status', '');
          send('ui/initialize', { appInfo: { name: 'Azure Catalyst · Upload inventory', version: '0.2.0' }, appCapabilities: {}, protocolVersion: '2025-06-18' }, 8000)
            .then(function (res) { applyTheme(res && res.hostContext); window.parent.postMessage({ jsonrpc: '2.0', method: 'ui/notifications/initialized', params: {} }, '*'); },
                  function () { })
            .then(function () { show('status', ''); });
        })();
        </script>
        </body>
        </html>
        """;
}
