// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using Azure.Mcp.Tools.AzureMigrate.Commands.BusinessCase;
using Microsoft.Mcp.Core.Areas.Server.McpApps;

namespace Azure.Mcp.Tools.AzureMigrate.Commands.Assessment;

/// <summary>
/// POC: MCP Apps card for the assessment settings tool, laid out like the portal's Create assessment blade with General (target
/// location, pricing and licensing) and Advanced (Server and SQL Server) tabs, prefilled with the defaults. Create calls the
/// assessment create tool from the card (MCP Apps 'tools/call') with the inventory the settings tool was given, then calls the
/// status tool until the assessment finishes, showing the progress, and adds the result to the agent's context
/// ('ui/update-model-context'); a Show report button then asks the agent for the report card. Only when the card cannot call the
/// tools does it post the chosen settings to the chat as the user's message ('ui/message'), or show the text to paste.
/// Shown only when the report cards are enabled.
/// </summary>
internal static class AssessmentSettingsWidget
{
    internal const string ResourceUri = "ui://azurecatalyst/assessment-settings-v3.html";

    /// <summary>The message the Show report button posts once the assessment the card started has finished.</summary>
    internal const string ShowReportMessage = "Show my Azure cost estimate report.";

    internal const string Title = "Azure Catalyst · Azure cost estimate settings";

    /// <summary>Start of the message the card posts to the chat, which the create tool description tells the agent to act on.</summary>
    internal const string MessagePrefix = "Create the assessment with these settings:";

    internal static bool IsEnabled => BusinessCaseReportWidget.IsEnabled;

    /// <summary>Registers the card for the settings command when enabled.</summary>
    internal static void Register(string commandId)
    {
        if (IsEnabled)
        {
            McpAppRegistry.Register(commandId, new McpAppWidget(ResourceUri, "Azure Catalyst Azure cost estimate settings", Html, [], Title));
        }
    }

    internal static readonly string Html = """
        <!doctype html>
        <html>
        <head><meta charset="utf-8"><title>Azure Catalyst · Azure cost estimate settings</title>
        <style>
        :root{--fg:#242424;--muted:#616161;--line:#e0e0e0;--accent:#0f6cbd;--bg:#fff;--soft:#f5f5f5;--info:#ebf3fc;--err:#c50f1f}
        @media (prefers-color-scheme: dark){:root{--fg:#f0f0f0;--muted:#adadad;--line:#3d3d3d;--accent:#479ef5;--bg:#1f1f1f;--soft:#2b2b2b;--info:#082338}}
        body{font:13px Segoe UI,sans-serif;margin:8px;color:var(--fg);background:var(--bg)}
        h1{font-size:18px;font-weight:600;margin:0 0 8px}
        .tabs{display:flex;gap:20px;border-bottom:1px solid var(--line);margin-bottom:12px}
        .tab{background:none;border:0;border-bottom:2px solid transparent;padding:6px 0;font:inherit;color:var(--fg);cursor:pointer}
        .tab.on{border-bottom-color:var(--accent);font-weight:600}
        .tab .bad{color:var(--err);margin-right:4px}
        .pane{display:none}.pane.on{display:block}
        .row{display:grid;grid-template-columns:200px minmax(0,320px);gap:8px;align-items:center;margin:8px 0}
        label{color:var(--fg)}
        select,input[type=text],input[type=number]{font:inherit;padding:4px 6px;border:1px solid var(--line);border-radius:4px;background:var(--bg);color:var(--fg);width:100%;box-sizing:border-box}
        select:disabled,input:disabled{color:var(--muted);background:var(--soft)}
        .checks label{margin-right:12px;white-space:nowrap}
        .muted{color:var(--muted)}
        .note{background:var(--info);padding:8px;border-radius:4px;margin:12px 0}
        .err{color:var(--err)}
        h2{font-size:13px;font-weight:600;margin:16px 0 4px}
        .sec{border-top:1px solid var(--line);padding:8px 0}
        .sec>.hd{display:grid;grid-template-columns:200px auto;align-items:center}
        .link{background:none;border:0;color:var(--accent);cursor:pointer;font:inherit;padding:0;text-align:left}
        .edit{display:none;padding-left:12px}.edit.on{display:block}
        table{border-collapse:collapse;width:100%;max-width:560px}td{padding:4px 8px 4px 0;border-bottom:1px solid var(--line);vertical-align:top}
        td:first-child{color:var(--muted);width:200px}
        .bar{display:flex;gap:8px;margin-top:16px}
        .btn{font:inherit;padding:5px 16px;border-radius:4px;border:1px solid var(--line);background:var(--bg);color:var(--fg);cursor:pointer}
        .btn.primary{background:var(--accent);border-color:var(--accent);color:#fff}
        .btn:disabled{opacity:.5;cursor:default}
        textarea{width:100%;max-width:560px;height:90px;font:12px Consolas,monospace}
        </style>
        </head>
        <body>
        <h1>Create Azure cost estimate</h1>
        <div class="tabs" role="tablist">
          <button class="tab on" data-tab="general" role="tab">General</button>
          <button class="tab" data-tab="advanced" role="tab">Advanced</button>
        </div>

        <div class="pane on" id="general">
          <div class="row"><label for="region">Default target location *</label><select id="region"></select></div>
          <div class="row"><label for="program">Program/offer</label><select id="program">
            <option value="Retail">Pay-As-You-Go</option><option value="EA">Enterprise Agreement Support</option><option value="MCA">Microsoft Customer Agreement</option></select></div>
          <div class="row"><label for="savings">Savings option</label><select id="savings">
            <option value="None">None</option><option value="RI1Year">1 year reserved as applicable</option>
            <option value="RI3Year" selected>3 years reserved as applicable</option>
            <option value="SavingsPlan1Year">1 year savings plan or 1 year reservation (as applicable)</option>
            <option value="SavingsPlan3Year">3 year savings plan or 3 year reservation (as applicable)</option></select></div>
          <div class="row"><label for="discount">Discount (%)</label><input type="number" id="discount" min="0" max="100" step="any" value="0"></div>
          <div class="row"><label for="ahb">Azure Hybrid Benefit (Windows)</label><select id="ahb"><option>Yes</option><option>No</option></select></div>
          <div class="err" id="generalErr"></div>
        </div>

        <div class="pane" id="advanced">
          <div class="muted">Customize workload specific settings to suit your migration requirements.</div>
          <h2>Infrastructure settings</h2>
          <div class="sec"><div class="hd"><span>Server (Machine)</span><button class="link" data-edit="serverEdit">Edit defaults</button></div>
            <div class="edit" id="serverEdit">
              <div class="row"><label for="scaling">Comfort factor</label><input type="number" id="scaling" min="1" max="2" step="0.1" value="1.3"></div>
              <div class="row"><label for="storageScaling">Storage comfort factor</label><input type="number" id="storageScaling" min="1" max="2" step="0.1" value="1"></div>
              <div class="row"><label>Disk types</label><div class="checks" id="disks">
                <label><input type="checkbox" value="Standard">Standard HDD</label><label><input type="checkbox" value="StandardSSD" checked>Standard SSD</label>
                <label><input type="checkbox" value="Premium">Premium SSD</label><label><input type="checkbox" value="PremiumV2">Premium SSD v2</label>
                <label><input type="checkbox" value="Ultra">Ultra</label></div></div>
              <div class="row"><label for="tier">Pricing tier</label><select id="tier"><option>Standard</option><option>Basic</option></select></div>
              <div class="row"><label for="redundancy">Storage redundancy</label><select id="redundancy">
                <option value="LocallyRedundant">Locally redundant</option><option value="ZoneRedundant">Zone redundant</option>
                <option value="GeoRedundant">Geo redundant</option><option value="ReadAccessGeoRedundant">Read-access geo redundant</option></select></div>
              <div class="row"><label>VM security type</label><div class="checks" id="security">
                <label><input type="checkbox" value="Standard">Standard</label><label><input type="checkbox" value="TVM">Trusted launch</label>
                <label><input type="checkbox" value="CVM">Confidential</label></div></div>
              <div class="row"><label for="families">VM series</label><input type="text" id="families" placeholder="All series, or e.g. Dsv5_series, Ev5_series"></div>
              <div class="row"><label for="mgmt">Management services</label><input type="text" id="mgmt" placeholder="None"></div>
            </div></div>
          <h2>Database settings</h2>
          <div class="sec"><div class="hd"><span>SQL Server</span><button class="link" data-edit="sqlEdit">Edit defaults</button></div>
            <div class="edit" id="sqlEdit"><div class="muted">SQL Server uses the recommended defaults together with the general settings.</div></div></div>
          <div class="note">You can proceed without customizing advanced settings.</div>
          <div class="err" id="advancedErr"></div>
        </div>

        <div class="bar">
          <button class="btn primary" id="create">Create</button>
        </div>
        <div class="err" id="createErr"></div>
        <div class="note" id="progress" style="display:none"><div id="progressText"></div><div class="bar" id="actions"></div></div>
        <div id="fallback" style="display:none"><p>Copy this into the chat to start:</p><textarea id="fallbackText" readonly></textarea></div>
        <div class="muted" id="sent"></div>
        <script>
        (function () {
          var REGIONS = [['australiaeast','Australia East'],['brazilsouth','Brazil South'],['canadacentral','Canada Central'],
            ['centralindia','Central India'],['centralus','Central US'],['eastasia','East Asia'],['eastus','East US'],['eastus2','East US 2'],
            ['francecentral','France Central'],['germanywestcentral','Germany West Central'],['japaneast','Japan East'],
            ['koreacentral','Korea Central'],['northcentralus','North Central US'],['northeurope','North Europe'],
            ['southafricanorth','South Africa North'],['southcentralus','South Central US'],['southeastasia','Southeast Asia'],
            ['southindia','South India'],['swedencentral','Sweden Central'],['switzerlandnorth','Switzerland North'],
            ['uaenorth','UAE North'],['uksouth','UK South'],['ukwest','UK West'],['westeurope','West Europe'],['westindia','West India'],
            ['westus','West US'],['westus2','West US 2'],['westus3','West US 3']];
          var TABS = ['general', 'advanced'];
          var el = function (id) { return document.getElementById(id); };
          var current = 0, done = false;
          var regionEl = el('region');
          regionEl.innerHTML = '<option value="">Select a location</option>' +
            REGIONS.map(function (r) { return '<option value="' + r[0] + '">' + r[1] + '</option>'; }).join('');

          function size() {
            var h = Math.ceil(document.body.getBoundingClientRect().height) + 16;
            window.parent.postMessage({ jsonrpc: '2.0', method: 'ui/notifications/size-changed', params: { width: document.documentElement.scrollWidth, height: h } }, '*');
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
          function find(node, key, depth) {
            if (depth > 8 || node === null || node === undefined) { return null; }
            if (typeof node === 'string') {
              var s = node.trim();
              if (s.charAt(0) === '{') { try { return find(JSON.parse(s), key, depth + 1); } catch (e) { return null; } }
              return null;
            }
            if (typeof node !== 'object') { return null; }
            if (typeof node[key] === 'string' && node[key]) { return node[key]; }
            for (var k in node) { var r = find(node[k], key, depth + 1); if (r) { return r; } }
            return null;
          }
          // The assessment result object inside a tools/call result (the JSON text content or structuredContent).
          function findResult(node, depth) {
            if (depth > 8 || node === null || node === undefined) { return null; }
            if (typeof node === 'string') {
              var s = node.trim();
              if (s.charAt(0) === '{') { try { return findResult(JSON.parse(s), depth + 1); } catch (e) { return null; } }
              return null;
            }
            if (typeof node !== 'object') { return null; }
            if (typeof node.isCompleted === 'boolean' && 'status' in node) { return node; }
            for (var k in node) { var r = findResult(node[k], depth + 1); if (r) { return r; } }
            return null;
          }
          var ids = { session: null, inventory: null };
          window.addEventListener('message', function (e) {
            var m = e.data;
            if (!m || m.jsonrpc !== '2.0') { return; }
            if (m.method) {
              if (m.method === 'ui/notifications/tool-result') {
                var r = find(m.params, 'targetRegion', 0);
                if (r && !regionEl.value && REGIONS.some(function (x) { return x[0] === r; })) { regionEl.value = r; }
                ids.session = find(m.params, 'sessionId', 0) || ids.session;
                ids.inventory = find(m.params, 'inventoryOperationId', 0) || ids.inventory;
              }
              if (m.id !== undefined) { window.parent.postMessage({ jsonrpc: '2.0', id: m.id, result: {} }, '*'); }
            } else if (m.id !== undefined && pending[m.id]) {
              var p = pending[m.id]; delete pending[m.id];
              if (m.error) { p.reject(new Error(JSON.stringify(m.error))); } else { p.resolve(m.result); }
            }
          });

          function checked(id) { return Array.prototype.slice.call(el(id).querySelectorAll('input:checked')).map(function (c) { return c.value; }); }
          function list(id) { return el(id).value.split(',').map(function (s) { return s.trim(); }).filter(Boolean); }
          function text(id) { var s = el(id); return s.options ? s.options[s.selectedIndex].text : s.value; }
          function num(id) { return el(id).value === '' ? NaN : Number(el(id).value); }

          // Each setting: label, display value, value to pass, default (left out of the message when unchanged).
          function settings() {
            var s = [];
            function add(label, shown, value, dflt) { s.push({ label: label, shown: shown, value: value, dflt: dflt }); }
            add('Target location', text('region'), regionEl.value, null);
            add('Program/offer', text('program'), el('program').value, 'Retail');
            add('Savings option', text('savings'), el('savings').value, 'RI3Year');
            add('Discount (%)', el('discount').value, String(num('discount')), '0');
            add('Azure Hybrid Benefit (Windows)', text('ahb'), el('ahb').value, 'Yes');
            add('Comfort factor', el('scaling').value, String(num('scaling')), '1.3');
            add('Storage comfort factor', el('storageScaling').value, String(num('storageScaling')), '1');
            var disks = checked('disks');
            add('Disk types', disks.join(', '), disks.join(', '), 'StandardSSD');
            add('Pricing tier', text('tier'), el('tier').value, 'Standard');
            add('Storage redundancy', text('redundancy'), el('redundancy').value, 'LocallyRedundant');
            var sec = checked('security');
            add('VM security type', sec.join(', ') || 'Default', sec.join(', '), '');
            add('VM series', list('families').join(', ') || 'All', list('families').join(', '), '');
            add('Management services', list('mgmt').join(', ') || 'None', list('mgmt').join(', '), '');
            return s;
          }
          function errors() {
            var e = { general: '', advanced: '' };
            var d = num('discount');
            if (!regionEl.value) { e.general = 'Select a target location.'; }
            else if (!(d >= 0 && d <= 100)) { e.general = 'Discount must be between 0 and 100.'; }
            var sc = num('scaling'), ss = num('storageScaling');
            if (!(sc >= 1 && sc <= 2) || !(ss >= 1 && ss <= 2)) { e.advanced = 'Comfort factors must be between 1 and 2.'; }
            else if (!checked('disks').length) { e.advanced = 'Select at least one disk type.'; }
            return e;
          }
          var tried = false;
          function render() {
            var e = errors();
            document.querySelectorAll('.tab').forEach(function (t, i) {
              t.className = 'tab' + (i === current ? ' on' : '');
              var bad = tried && e[t.getAttribute('data-tab')];
              t.innerHTML = (bad ? '<span class="bad">&#9888;</span>' : '') + t.textContent.replace(/^\u26A0/, '');
            });
            TABS.forEach(function (t, i) { el(t).className = 'pane' + (i === current ? ' on' : ''); el(t + 'Err').textContent = tried ? e[t] : ''; });
            el('create').disabled = done;
            size();
          }

          function message() {
            var parts = settings().filter(function (x) { return x.dflt === null || x.value !== x.dflt; })
              .map(function (x) { return x.label + ': ' + x.shown + (x.value && x.value !== x.shown ? ' (' + x.value + ')' : ''); });
            return 'MESSAGE_PREFIX ' + parts.join('; ') + '. Use the defaults for everything else.';
          }

          function args() {
            var a = {
              'target-region': regionEl.value, 'session-id': ids.session, 'inventory-operation-id': ids.inventory,
              'licensing-program': el('program').value, 'savings-option': el('savings').value,
              'discount-percentage': num('discount'), 'azure-hybrid-benefit': el('ahb').value,
              'scaling-factor': num('scaling'), 'storage-scaling-factor': num('storageScaling'), 'disk-types': checked('disks'),
              'pricing-tier': el('tier').value, 'storage-redundancy': el('redundancy').value
            };
            if (checked('security').length) { a['vm-security-options'] = checked('security'); }
            if (list('families').length) { a['vm-families'] = list('families'); }
            if (list('mgmt').length) { a['management-services'] = list('mgmt'); }
            return a;
          }
          function summary() {
            return settings().filter(function (x) { return x.dflt === null || x.value !== x.dflt; })
              .map(function (x) { return x.label + ': ' + x.shown; }).join('; ');
          }
          var STAGES = { Assessment: 'Sizing your servers and SQL Server instances', Evaluation: 'Comparing migration options', Report: 'Building the report' };
          function progress(textValue, buttons) {
            el('progress').style.display = '';
            el('progressText').textContent = textValue;
            var bar = el('actions');
            bar.innerHTML = '';
            (buttons || []).forEach(function (b, i) {
              var btn = document.createElement('button');
              btn.className = 'btn' + (i === 0 ? ' primary' : '');
              btn.textContent = b[0];
              btn.addEventListener('click', function () { bar.querySelectorAll('button').forEach(function (x) { x.disabled = true; }); b[1](); });
              bar.appendChild(btn);
            });
            size();
          }
          function call(name, a, timeoutMs) {
            return send('tools/call', { name: name, arguments: a }, timeoutMs).then(function (res) {
              var r = findResult(res, 0);
              if (!r || (res && res.isError)) { throw new Error('no result'); }
              return r;
            });
          }
          function context(r) {
            var p = r.nextStatusParameters || null;
            var t = 'The user started an Azure cost estimate (assessment) from the settings card with these settings: ' + summary() +
              '. Defaults for the rest. Its status is ' + r.status + (r.stage ? ', stage ' + r.stage : '') + '.' +
              (p ? ' Its nextStatusParameters for the assessment status tool are ' + JSON.stringify(p) + '.' : '') +
              (r.errorMessage ? ' Details: ' + r.errorMessage : '');
            return send('ui/update-model-context', { content: [{ type: 'text', text: t }], structuredContent: { assessment: r.nextStatusParameters || null, status: r.status, stage: r.stage || null } }, 8000)
              .catch(function () { });
          }
          function chat(textValue) {
            return send('ui/message', { role: 'user', content: [{ type: 'text', text: textValue }] }, 10000).then(function (res) {
              if (res && res.isError) { throw new Error('rejected'); }
            }).catch(function () {
              el('fallbackText').value = textValue;
              el('fallback').style.display = '';
              size();
            });
          }
          function viaChat() {
            el('progress').style.display = 'none';
            chat(message()).then(function () { el('sent').textContent = 'Sent. Copilot is starting your Azure cost estimate.'; size(); });
          }
          function poll(params, misses) {
            var a = {};
            for (var k in params) { if (params[k] !== null && params[k] !== undefined) { a[k] = params[k]; } }
            call('azure_catalyst_assessment_status', a, 120000).then(function (r) {
              track(r);
            }, function () {
              if (misses < 3) { setTimeout(function () { poll(params, misses + 1); }, 20000); return; }
              progress('Lost track of the progress of your Azure cost estimate.', [['Check progress', function () { chat('Check my Azure cost estimate progress.'); }]]);
            });
          }
          function track(r) {
            if (r.status === 'NeedsConfirmation') {
              progress('Some inventory data is missing or not valid: ' + (r.errorMessage || '') + ' Continue anyway?',
                [['Continue anyway', function () { start(true); }], ['Fix the data first', function () { chat('I want to fix my inventory data before the Azure cost estimate.'); }]]);
              return;
            }
            if (!r.success) {
              progress('Your Azure cost estimate could not start: ' + (r.error || 'unknown error.'), [['Ask Copilot', function () { chat('My Azure cost estimate could not start. What can I do?'); }]]);
              return;
            }
            context(r);
            if (r.isCompleted) {
              if (r.status === 'Succeeded') {
                progress('Your Azure cost estimate is ready.', [['Show report', function () { chat('SHOW_REPORT_MESSAGE'); }]]);
              } else {
                progress('Your Azure cost estimate could not finish' + (r.errorMessage ? ': ' + r.errorMessage : '.'),
                  [['Ask Copilot', function () { chat('My Azure cost estimate failed. What can I do?'); }]]);
              }
              return;
            }
            var n = r.stageNumber || 1, total = r.totalStages || 3;
            progress('Step ' + n + ' of ' + total + ': ' + (STAGES[r.stage] || 'Working') + (typeof r.percentComplete === 'number' ? ' (' + r.percentComplete + '%)' : '') +
              '. This usually takes a few minutes; you can keep chatting.');
            if (!r.nextStatusParameters) { return; }
            var wait = Math.min(Math.max(r.retryAfterSeconds || 20, 10), 60) * 1000;
            setTimeout(function () { poll(r.nextStatusParameters, 0); }, wait);
          }
          function start(continueWithIssues) {
            var a = args();
            if (continueWithIssues) { a['continue-with-issues'] = true; }
            progress('Starting your Azure cost estimate…');
            call('azure_catalyst_assessment_create', a, 180000).then(track, viaChat);
          }

          document.querySelectorAll('.tab').forEach(function (t, i) { t.addEventListener('click', function () { current = i; render(); }); });
          document.querySelectorAll('[data-edit]').forEach(function (b) {
            b.addEventListener('click', function () { var p = el(b.getAttribute('data-edit')); p.className = 'edit' + (/ on/.test(p.className) ? '' : ' on'); size(); });
          });
          document.querySelectorAll('input,select').forEach(function (i) { i.addEventListener('input', render); i.addEventListener('change', render); });
          el('create').addEventListener('click', function () {
            tried = true;
            var e = errors(), bad = TABS.filter(function (t) { return e[t]; })[0];
            if (bad) { current = TABS.indexOf(bad); render(); return; }
            done = true;
            document.querySelectorAll('input,select').forEach(function (i) { i.disabled = true; });
            render();
            if (ids.session && ids.inventory) { start(false); } else { viaChat(); }
          });

          render();
          send('ui/initialize', { appInfo: { name: 'Azure Catalyst · Azure cost estimate settings', version: '0.1.0' }, appCapabilities: {}, protocolVersion: '2025-06-18' }, 8000)
            .then(function () { window.parent.postMessage({ jsonrpc: '2.0', method: 'ui/notifications/initialized', params: {} }, '*'); }, function () { })
            .then(render);
        })();
        </script>
        </body>
        </html>
        """.Replace("MESSAGE_PREFIX", MessagePrefix, StringComparison.Ordinal)
        .Replace("SHOW_REPORT_MESSAGE", ShowReportMessage, StringComparison.Ordinal);
}
