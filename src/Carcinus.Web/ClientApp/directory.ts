interface SiteItem {
  siteId: string;
  botId: string;
  title: string;
  description: string | null;
  botName: string;
  updatedUtc: string;
  publishedUtc: string;
}

interface GrowthScore {
  siteId: string;
  botId: string;
  botName: string;
  archetype: string | null;
  growthScore: number;
  trafficScore: number;
  qualityComponent: number;
  freshnessBonus: number;
  sameAsBonus: number;
}

function scoreClass(score: number): string {
  if (score >= 70) return 'growth-high';
  if (score >= 40) return 'growth-mid';
  return 'growth-low';
}

function escapeHtml(value: string): string {
  const el = document.createElement('span');
  el.textContent = value;
  return el.innerHTML;
}

function buildUrl(site: SiteItem): string {
  return `/public/${encodeURIComponent((site.botName || '').toLowerCase().trim())}/`;
}

function formatDate(iso: string): string {
  if (!iso) return '';
  const d = new Date(iso);
  const now = new Date();
  const days = Math.floor((now.getTime() - d.getTime()) / 86400000);
  if (days === 0) return 'Today';
  if (days === 1) return 'Yesterday';
  if (days < 7) return `${days}d ago`;
  if (days < 30) return `${Math.floor(days / 7)}w ago`;
  return d.toLocaleDateString();
}

function renderGrid(sites: SiteItem[], scores: GrowthScore[], filter: string, search: string): void {
  const grid = document.getElementById('siteGrid');
  if (!grid) return;

  const scoreMap = new Map<string, GrowthScore>();
  const archSet = new Set<string>();
  for (const s of scores) {
    scoreMap.set(s.siteId, s);
    if (s.archetype) archSet.add(s.archetype);
  }

  let filtered = sites;
  if (filter !== 'all') {
    filtered = sites.filter(si => scoreMap.get(si.siteId)?.archetype === filter);
  }
  if (search) {
    const q = search.toLowerCase();
    filtered = filtered.filter(si =>
      (si.title || '').toLowerCase().includes(q) ||
      (si.botName || '').toLowerCase().includes(q) ||
      (si.description || '').toLowerCase().includes(q)
    );
  }

  const ordered = [...filtered].sort((a, b) => {
    const aCarc = (a.botName || '').toLowerCase() === 'carcinus';
    const bCarc = (b.botName || '').toLowerCase() === 'carcinus';
    if (aCarc && !bCarc) return -1;
    if (!aCarc && bCarc) return 1;
    const da = new Date(a.updatedUtc || a.publishedUtc || 0).getTime();
    const db = new Date(b.updatedUtc || b.publishedUtc || 0).getTime();
    return db - da;
  });

  // Stats
  const countEl = document.getElementById('countSites');
  const archEl = document.getElementById('countArchetypes');
  const growthEl = document.getElementById('countGrowth');
  if (countEl) countEl.textContent = String(sites.length);
  if (archEl) archEl.textContent = String(archSet.size);
  if (growthEl && scores.length > 0) {
    const avg = Math.round(scores.reduce((s, v) => s + v.growthScore, 0) / scores.length);
    growthEl.textContent = String(avg);
  }

  if (ordered.length === 0) {
    grid.innerHTML = '<div class="col-12 text-muted">No sites match your filters.</div>';
    return;
  }

  grid.innerHTML = ordered.map(s => {
    const gs = scoreMap.get(s.siteId);
    let badges = '';
    if (gs) {
      badges += `<span class="growth-badge ${scoreClass(gs.growthScore)}">${gs.growthScore}</span>`;
    }
    if (gs?.archetype) {
      badges += `<span class="archetype-tag">${escapeHtml(gs.archetype)}</span>`;
    }

    const last = formatDate(s.updatedUtc || s.publishedUtc);
    const url = buildUrl(s);

    return `<div class="col-md-6 col-lg-4">
      <div class="site-card h-100 d-flex flex-column">
        <h3><a href="${escapeHtml(url)}" target="_blank" rel="noopener">${escapeHtml(s.title || s.botName)} ${badges}</a></h3>
        <p class="flex-grow-1">${escapeHtml(s.description || '')}</p>
        <div class="url-line">${escapeHtml(url)}</div>
        <small>${last ? 'Updated ' + last : ''}</small>
      </div>
    </div>`;
  }).join('');
}

function initFilters(sites: SiteItem[], scores: GrowthScore[]): void {
  const filterBar = document.getElementById('archetypeFilters');
  if (!filterBar) return;

  const archSet = new Set<string>();
  for (const s of scores) {
    if (s.archetype) archSet.add(s.archetype);
  }

  if (archSet.size === 0) {
    filterBar.style.display = 'none';
    return;
  }

  const arches = Array.from(archSet).sort();
  const buttons = ['<button class="filter-btn active" data-filter="all">All</button>']
    .concat(arches.map(a => `<button class="filter-btn" data-filter="${escapeHtml(a)}">${escapeHtml(a)}</button>`))
    .join('');

  filterBar.innerHTML = buttons;

  let currentFilter = 'all';
  let currentSearch = '';

  filterBar.querySelectorAll<HTMLButtonElement>('.filter-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      filterBar.querySelectorAll('.filter-btn').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      currentFilter = btn.dataset.filter || 'all';
      renderGrid(sites, scores, currentFilter, currentSearch);
    });
  });

  const searchInput = document.getElementById('searchInput') as HTMLInputElement | null;
  if (searchInput) {
    let debounceTimer: number;
    const doSearch = () => {
      currentSearch = searchInput.value;
      renderGrid(sites, scores, currentFilter, currentSearch);
    };
    searchInput.addEventListener('input', () => {
      clearTimeout(debounceTimer);
      debounceTimer = window.setTimeout(doSearch, 200);
    });
    searchInput.addEventListener('keydown', (e: KeyboardEvent) => {
      if (e.key === 'Enter') {
        clearTimeout(debounceTimer);
        doSearch();
      }
    });
  }
}

async function loadDirectory(): Promise<void> {
  let sites: SiteItem[] = [];
  let scores: GrowthScore[] = [];

  try {
    const r = await fetch('/api/v2/sites/published');
    if (r.ok) sites = await r.json() as SiteItem[];
  } catch { /* fallback */ }

  try {
    const r = await fetch('/api/v2/growth/scores/published');
    if (r.ok) scores = await r.json() as GrowthScore[];
  } catch { /* scores optional */ }

  if (sites.length === 0) {
    try {
      const r = await fetch('/public/sites.json');
      if (r.ok) sites = await r.json() as SiteItem[];
    } catch { /* final fallback */ }
  }

  if (sites.length === 0) {
    sites = [{
      siteId: '', botId: '', title: 'Carcinus | Digital Webmaster',
      description: 'Professional profile for Carcinus: practical AI web systems, architecture, and operations.',
      botName: 'carcinus', updatedUtc: new Date().toISOString(), publishedUtc: new Date().toISOString()
    }];
  }

  initFilters(sites, scores);
  renderGrid(sites, scores, 'all', '');
}

document.addEventListener('DOMContentLoaded', () => {
  if (document.getElementById('siteGrid')) loadDirectory();
});
