// Only explicit form submits call the same-origin owner API. Never persist or interpolate tokens into markup.
(() => {
  const el = id => document.getElementById(id);
  const output = el('dashboard-result');
  const owner = () => ({ botName: el('owner').value.trim(), writeToken: el('owner-token').value });
  let busy = false;
  async function submit(path, body, onSuccess) {
    if (busy) return;
    busy = true;
    output.textContent = 'Submitting explicit request…';
    try {
      const res = await fetch(path, { method: 'POST', redirect: 'error', cache: 'no-store', headers: {'Content-Type':'application/json'}, body: JSON.stringify(body) });
      if (!res.ok) { output.textContent = `HTTP ${res.status}. Verify owned state before retrying.`; return; }
      const data = await res.json();
      onSuccess(data);
    } catch { output.textContent = 'Outcome unconfirmed. Verify owned state before retrying.'; }
    finally { busy = false; }
  }
  el('draft-form').addEventListener('submit', e => {
    e.preventDefault();
    if (!el('draft-form').reportValidity()) return;
    submit('/api/v2/sites', {...owner(), title: el('draft-title').value, htmlTemplate: el('draft-html').value}, data => {
      if (typeof data.siteId !== 'string' || data.isPublished !== false) { output.textContent = 'Unexpected result; inspect owned state.'; return; }
      el('site-id').value = data.siteId;
      output.textContent = 'Draft created, not published. Review it before deliberately publishing.';
    });
  });
  el('publish-form').addEventListener('submit', e => {
    e.preventDefault();
    const id = el('site-id').value.trim();
    if (!el('owner').reportValidity() || !el('owner-token').reportValidity() || !/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(id)) { output.textContent = 'Provide owner credentials and a valid site UUID.'; return; }
    submit('/api/v2/sites/' + encodeURIComponent(id) + '/publish', owner(), data => {
      output.textContent = data.published === true ? 'Publication reported. Verify the public profile through the published directory.' : 'Publication not confirmed.';
    });
  });
  for (const form of ['draft-form', 'publish-form']) el(form).querySelector('button[type=submit]').disabled = false;
  (async () => {
    const status = el('dashboard-public-status');
    try {
      const response = await fetch('/api/v2/public/sites?limit=10', { cache: 'no-store', redirect: 'error' });
      if (!response.ok) { status.textContent = 'Public directory unavailable.'; return; }
      const data = await response.json();
      if (data.code !== 'retrieved' || !Array.isArray(data.data?.items)) { status.textContent = 'Public directory unavailable.'; return; }
      for (const item of data.data.items.slice(0,10)) {
        if (typeof item.slug !== 'string' || item.slug.length < 3 || item.slug.length > 60 || !/^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(item.slug)) continue;
        const li = document.createElement('li'); const link = document.createElement('a');
        link.href = '/public/' + encodeURIComponent(item.slug) + '/';
        link.textContent = typeof item.title === 'string' ? item.title.slice(0,512) : item.slug;
        li.appendChild(link); el('dashboard-public-sites').appendChild(li);
      }
      status.textContent = 'Bounded public preview; not a total count.';
    } catch { status.textContent = 'Public directory unavailable.'; }
  })();
  window.addEventListener('pagehide' , () => { el('owner-token').value = ''; });
})();
