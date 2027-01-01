import { GENRES } from './genres.js';

const $ = (s) => document.querySelector(s);
let activeId = new URLSearchParams(location.search).get('genre') || GENRES[0].id;
if (!GENRES.some((g) => g.id === activeId)) activeId = GENRES[0].id;

function renderNav(filter = '') {
    const q = filter.trim().toLowerCase();
    const list = $('#en-nav-list');
    list.innerHTML = '';
    const hits = GENRES.filter((g) => {
        if (!q) return true;
        const hay = `${g.title} ${g.span} ${g.region} ${g.lead} ${g.sources.join(' ')} ${g.games.map((x) => x.name).join(' ')}`.toLowerCase();
        return hay.includes(q);
    });
    for (const g of hits) {
        const b = document.createElement('button');
        b.type = 'button';
        b.className = `en-nav-item${g.id === activeId ? ' is-active' : ''}`;
        b.innerHTML = `<strong>${g.title}</strong><small>${g.span}</small>`;
        b.addEventListener('click', () => {
            activeId = g.id;
            history.replaceState(null, '', `?genre=${g.id}`);
            renderNav($('#en-filter').value);
            renderArticle(g);
            window.scrollTo({ top: 0, behavior: 'smooth' });
        });
        list.appendChild(b);
    }
    if (hits.length === 0) {
        list.innerHTML = '<p style="font-size:0.82rem;color:var(--en-muted);margin:0.4rem;">No matching genre articles.</p>';
    }
}

function renderArticle(g) {
    document.title = `${g.title} · Encyclopedia of Games & Play`;
    const tableHtml = g.table
        ? `<table class="en-spec-table"><thead><tr>${g.table.headers.map((h) => `<th>${h}</th>`).join('')}</tr></thead><tbody>${g.table.rows.map((r) => `<tr>${r.map((c) => `<td>${c}</td>`).join('')}</tr>`).join('')}</tbody></table>`
        : '';

    $('#en-article').innerHTML = `
        <span class="en-kicker">${g.span} · ${g.region}</span>
        <h1>${g.title}</h1>
        <p class="en-lead">${g.lead}</p>
        ${g.paragraphs.map((p) => `<p>${p}</p>`).join('')}
        ${tableHtml}
        <div class="en-lore"><strong>Archivist’s Note:</strong> ${g.lore}</div>
        <figure class="en-diagram">
            ${g.diagramSvg}
            <figcaption>${g.diagramCaption}</figcaption>
        </figure>
        <h2>Chronological Milestones</h2>
        <ul class="en-timeline">
            ${g.timeline.map((m) => `<li><span class="en-year">${m.year}</span> ${m.text}</li>`).join('')}
        </ul>
        <h2>Try Representative Playable Examples</h2>
        <div class="en-gallery">
            ${g.games.map((gm) => `
                <a class="en-game-card" href="${gm.href}">
                    <img src="${gm.img}" width="640" height="400" loading="lazy" alt="${gm.name}" />
                    <div class="en-game-body">
                        <strong>${gm.name}</strong>
                        <small>${gm.meta}</small>
                        <span class="en-play-pill">▶ Play now</span>
                    </div>
                </a>
            `).join('')}
        </div>
        <h2>Cited Sources &amp; Further Reading</h2>
        <ol class="en-sources">
            ${g.sources.map((s) => `<li>${s}</li>`).join('')}
        </ol>
    `;
}

$('#en-filter').addEventListener('input', (e) => renderNav(e.target.value));
$('#btn-mode').addEventListener('click', () => {
    const next = document.body.dataset.mode === 'paper' ? 'dark' : 'paper';
    document.body.dataset.mode = next;
    $('#btn-mode').textContent = next === 'paper' ? 'Dark Gallery' : 'Manuscript Paper';
});

renderNav();
renderArticle(GENRES.find((g) => g.id === activeId));
