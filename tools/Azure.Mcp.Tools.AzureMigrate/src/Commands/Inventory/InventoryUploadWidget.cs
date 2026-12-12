// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Microsoft.Mcp.Core.Areas.Server.McpApps;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Inventory;

/// <summary>
/// POC: MCP Apps upload widget for the inventory create tool (not the text-only update tool). The host renders it with the tool result; it reads
/// the write-only SAS URL from 'uploadCommand', lets the user pick the file, PUTs it straight to blob storage from the browser
/// (needs storage CORS for the host's widget origin). It does not track the inventory: the agent waits for it and then calls the
/// status tool once, whose card shows the summary together with the agent's reply, so the panel never shows a stale state.
/// Enabled only when <see cref="DomainsSetting"/> lists the storage origins the widget may connect to.
/// </summary>
internal static class InventoryUploadWidget
{
    internal const string ResourceUri = "ui://azuremigrate/inventory-upload-v6.html";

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
        :root{color-scheme:light;--fg:#242424;--fg2:#616161;--fg3:#424242;--card:#fff;--line:#e0e0e0;--dash:#c7c7c7;--well:#fafafa;--hot:#ebf3fc;--chip:#f0f0f0;--brand:#0f6cbd;--brand-hover:#115ea3;--brand-fg:#0f6cbd;--off-bg:#e0e0e0;--off-fg:#a0a0a0;--ok:#0e700e;--err:#b10e1c;--shadow:rgba(0,0,0,.06)}
        :root[data-theme=dark]{color-scheme:dark;--fg:#fff;--fg2:#adadad;--fg3:#d6d6d6;--card:#292929;--line:#3d3d3d;--dash:#666;--well:#1f1f1f;--hot:#082338;--chip:#3d3d3d;--brand:#115ea3;--brand-hover:#0f6cbd;--brand-fg:#479ef5;--off-bg:#3d3d3d;--off-fg:#707070;--ok:#54b054;--err:#dc626d;--shadow:rgba(0,0,0,.3)}
        @media (prefers-color-scheme:dark){:root:not([data-theme]){color-scheme:dark;--fg:#fff;--fg2:#adadad;--fg3:#d6d6d6;--card:#292929;--line:#3d3d3d;--dash:#666;--well:#1f1f1f;--hot:#082338;--chip:#3d3d3d;--brand:#115ea3;--brand-hover:#0f6cbd;--brand-fg:#479ef5;--off-bg:#3d3d3d;--off-fg:#707070;--ok:#54b054;--err:#dc626d;--shadow:rgba(0,0,0,.3)}}
        body{font:13px/1.4 'Segoe UI',-apple-system,sans-serif;margin:4px;color:var(--fg);background:transparent}
        .card{border:1px solid var(--line);border-radius:8px;background:var(--card);padding:14px 16px;box-shadow:0 1px 2px var(--shadow)}
        .head{display:flex;gap:12px;align-items:flex-start}
        .logo{flex:none;width:32px;height:32px;border-radius:6px;background:linear-gradient(135deg,#0078d4,#5c2d91);display:flex;align-items:center;justify-content:center}
        .title{font-weight:600;font-size:14px}
        .muted{color:var(--fg2)}
        .ok{color:var(--ok)}.err{color:var(--err)}
        .brand{color:var(--brand-fg)}
        #hint{margin-top:2px}
        .drop{margin-top:12px;border:1.5px dashed var(--dash);border-radius:8px;padding:18px 12px;text-align:center;background:var(--well);cursor:pointer;transition:border-color .15s,background .15s}
        .drop:hover,.drop:focus{border-color:var(--brand-fg);outline:none}
        .drop.over{border-color:var(--brand-fg);border-style:solid;background:var(--hot)}
        .drop.busy{cursor:default;opacity:.55;pointer-events:none}
        .drop .lead{font-weight:600;margin-top:6px}
        .drop button{font:inherit;font-weight:600;padding:5px 14px;margin-top:8px;border:1px solid var(--brand);border-radius:4px;background:var(--brand);color:#fff;cursor:pointer}
        .drop button:hover{background:var(--brand-hover);border-color:var(--brand-hover)}
        .drop button:disabled{background:var(--off-bg);border-color:var(--off-bg);color:var(--off-fg);cursor:default}
        .chips{margin-top:10px;display:flex;gap:4px;justify-content:center;flex-wrap:wrap;align-items:center}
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
        .foot{margin-top:10px;font-size:12px;display:flex;gap:6px;align-items:center}
        </style>
        </head>
        <body>
        <div class="card">
        <div class="head">
          <div class="logo" aria-hidden="true"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="#fff" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M4 7h16M4 12h16M4 17h10"/></svg></div>
          <div><div class="title" id="title">Azure Catalyst inventory</div><div class="muted" id="hint">Starting...</div></div>
        </div>
        <div class="drop" id="drop" style="display:none" tabindex="0" role="button" aria-label="Choose or drop your inventory file">
          <svg class="brand" width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 18a4.5 4.5 0 0 1-.6-8.96A6 6 0 0 1 18 8.5a4 4 0 0 1-.5 9.5"/><path d="M12 12v8M9 15l3-3 3 3"/></svg>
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
          function onToolResult(params) {
            var r = findResult(params, 0);
            if (!r || ctx.uploadUrl) { show('status', ''); return; }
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
            ctx.sessionId = r.sessionId; ctx.operationId = r.operationId;
            var m = /"(https:\/\/[^"]+)"\s+--from-to/.exec(r.uploadCommand || '');
            if (!m) {
              // The host renders the panel on every call of the tool, including text-only updates. Show progress, not a file picker.
              el('title').textContent = 'Updating your inventory';
              show('hint', 'Applying your change; nothing needs to be uploaded. Copilot posts the result in the chat when it is done.', 'muted');
              return;
            }
            ctx.uploadUrl = m[1];
            el('title').textContent = 'Upload your inventory file';
            dropEl.style.display = ''; el('foot').style.display = '';
            setReady(true);
            show('hint', 'Azure Catalyst uses AI-powered discovery to transform inventory exports from tools such as ServiceNow, Ansible, Dynatrace, RVTools, and similar tools into a migration-ready inventory for modernization insights and recommendations.', 'muted');
            show('status', 'Waiting for your file to be uploaded...', 'wait');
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

          function canPick() { return !!ctx.uploadUrl && !busy; }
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
                show('status', 'Building your inventory. Copilot posts the result in the chat when it is ready.', 'wait');
                // Register the upload with the server, so the agent's running wait returns and it starts reporting processing.
                send('tools/call', { name: 'azure_catalyst_inventory_wait', arguments: { 'session-id': ctx.sessionId, 'operation-id': ctx.operationId, 'uploaded': true } }, 20000)
                  .then(function () { }, function () { });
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
