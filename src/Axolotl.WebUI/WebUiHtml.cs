namespace Axolotl.Mesh.WebUI;

/// <summary>
/// Provides the dependency-free Axolotl WebUI document.
/// </summary>
internal static class WebUiHtml
{
    /// <summary>
    /// Gets the complete WebUI document.
    /// </summary>
    public const string Content = """
        <!doctype html>
        <html lang="en">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <title>Axolotl Operations</title>
          <style>
            :root { color-scheme: light; font-family: Inter, system-ui, sans-serif; color: #1a2634; background: #f5f7f8; }
            body { margin: 0; }
            header { background: #0b5962; color: #ffffff; padding: 20px 28px; }
            h1 { margin: 0; font-size: 22px; font-weight: 650; }
            main { display: grid; grid-template-columns: minmax(250px, 32%) 1fr; gap: 16px; padding: 16px; min-height: calc(100vh - 64px); }
            section { background: #ffffff; border: 1px solid #d7dfe2; border-radius: 6px; padding: 16px; min-width: 0; }
            h2 { margin: 0 0 12px; font-size: 16px; }
            .toolbar, .fields { display: flex; gap: 8px; align-items: center; margin-bottom: 12px; }
            .fields { flex-wrap: wrap; }
            input, textarea, select { box-sizing: border-box; border: 1px solid #aebcc1; border-radius: 4px; font: inherit; padding: 8px; }
            textarea { width: 100%; min-height: 330px; resize: vertical; font-family: ui-monospace, monospace; font-size: 13px; line-height: 1.45; }
            button { background: #0b5962; border: 1px solid #0b5962; border-radius: 4px; color: #ffffff; cursor: pointer; font: inherit; padding: 8px 11px; }
            button.secondary { background: #ffffff; color: #0b5962; }
            button.danger { background: #a42d2d; border-color: #a42d2d; }
            #definitions { display: grid; gap: 6px; }
            .definition { background: #ffffff; border: 1px solid #d7dfe2; border-radius: 4px; color: #1a2634; text-align: left; width: 100%; }
            .definition.invalid { border-left: 4px solid #a42d2d; }
            .definition small { color: #53636a; display: block; margin-top: 3px; }
            pre { background: #eef3f4; border: 1px solid #d7dfe2; border-radius: 4px; max-height: 240px; overflow: auto; padding: 10px; white-space: pre-wrap; }
            .status { color: #53636a; font-size: 13px; min-height: 19px; }
            @media (max-width: 760px) { main { grid-template-columns: 1fr; } }
          </style>
        </head>
        <body>
          <header><h1>Axolotl Operations</h1></header>
          <main>
            <section><div class="toolbar"><h2>Definitions</h2><button class="secondary" onclick="loadDefinitions()">Refresh</button></div><div id="definitions"></div></section>
            <section>
              <h2 id="editor-title">Definition</h2>
              <div class="fields"><input id="id" placeholder="storage identifier" style="flex:2"><select id="format"><option value="yaml">YAML</option></select><button onclick="saveDefinition()">Save</button><button class="danger" onclick="deleteDefinition()">Delete</button></div>
              <textarea id="content" placeholder="Select a definition or enter YAML content."></textarea>
              <p id="status" class="status"></p>
              <h2>Test Operation</h2>
              <div class="fields"><input id="operation-key" placeholder="operation key" style="flex:1"><button onclick="executeOperation()">Execute</button></div>
              <textarea id="payload" style="min-height:100px" placeholder='{"example":"payload"}'></textarea>
              <pre id="result">No operation has been executed.</pre>
            </section>
          </main>
          <script>
            const api = 'api/';
            const status = text => document.getElementById('status').textContent = text;
            async function request(path, options) { const response = await fetch(api + path, options); if (!response.ok) throw new Error(await response.text() || response.statusText); return response.status === 204 ? null : response.json(); }
            async function loadDefinitions() { try { const data = await request('definitions'); const host = document.getElementById('definitions'); host.innerHTML = ''; data.forEach(d => { const button = document.createElement('button'); button.className = 'definition' + (d.isValid ? '' : ' invalid'); button.innerHTML = `<strong>${d.operationKey || d.id}</strong><small>${d.version || d.format} · ${d.kind || 'invalid'}</small>`; button.onclick = () => loadDefinition(d.id); host.appendChild(button); }); status(`${data.length} definition(s) loaded.`); } catch (error) { status(error.message); } }
            async function loadDefinition(id) { try { const data = await request('definitions/' + encodeURIComponent(id)); document.getElementById('id').value = data.definition.id; document.getElementById('format').value = data.definition.format; document.getElementById('content').value = data.definition.content; document.getElementById('operation-key').value = data.summary.operationKey || ''; status(data.summary.isValid ? 'Definition is valid.' : data.summary.errors.map(e => e.message).join(' ')); } catch (error) { status(error.message); } }
            async function saveDefinition() { try { const id = document.getElementById('id').value; if (!id) throw new Error('A storage identifier is required.'); const data = await request('definitions/' + encodeURIComponent(id), { method:'PUT', headers:{'Content-Type':'application/json'}, body:JSON.stringify({format:document.getElementById('format').value, content:document.getElementById('content').value}) }); status(data.summary.isValid ? 'Definition saved.' : data.summary.errors.map(e => e.message).join(' ')); await loadDefinitions(); } catch (error) { status(error.message); } }
            async function deleteDefinition() { try { const id = document.getElementById('id').value; if (!id) return; await request('definitions/' + encodeURIComponent(id), { method:'DELETE' }); document.getElementById('content').value = ''; status('Definition deleted.'); await loadDefinitions(); } catch (error) { status(error.message); } }
            async function executeOperation() { try { const payloadText = document.getElementById('payload').value; const payload = payloadText ? JSON.parse(payloadText) : null; const data = await request('execute', { method:'POST', headers:{'Content-Type':'application/json'}, body:JSON.stringify({operationKey:document.getElementById('operation-key').value, payload}) }); document.getElementById('result').textContent = JSON.stringify(data, null, 2); } catch (error) { document.getElementById('result').textContent = error.message; } }
            loadDefinitions();
          </script>
        </body>
        </html>
        """;
}
