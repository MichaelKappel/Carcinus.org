"use strict";
// Helps on the pages of the research section. Every page is complete without it: lists are shown in full and steps stand below each other.
// What needs a script is marked with data-script and hidden until this one runs.
var Research;
(function (Research) {
    Research.all = (selector, within = document) => [...within.querySelectorAll(selector)];
    Research.byId = (id) => {
        const found = document.getElementById(id);
        if (!found)
            throw new Error(`The page has no element ${id}.`);
        return found;
    };
    Research.save = (name, type, content) => {
        const link = document.createElement("a");
        link.href = URL.createObjectURL(new Blob([content], { type }));
        link.download = name;
        link.click();
        URL.revokeObjectURL(link.href);
    };
    Research.escape = (text) => String(text).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
    // <div data-filter-for="list"> holds a search field, buttons with data-filter and a line that says how many are left. The parts of the list have data-category.
    const filter = (bar) => {
        var _a;
        const items = Research.all("[data-category]", Research.byId((_a = bar.dataset.filterFor) !== null && _a !== void 0 ? _a : ""));
        const buttons = Research.all("[data-filter]", bar);
        const search = bar.querySelector("input");
        const status = bar.querySelector("[data-filter-status]");
        let category = "all";
        const apply = () => {
            var _a, _b, _c;
            const word = (_a = search === null || search === void 0 ? void 0 : search.value.trim().toLowerCase()) !== null && _a !== void 0 ? _a : "";
            let left = 0;
            for (const item of items) {
                const text = `${(_b = item.textContent) !== null && _b !== void 0 ? _b : ""} ${(_c = item.dataset.words) !== null && _c !== void 0 ? _c : ""}`.toLowerCase();
                item.hidden = !(text.includes(word) && (category === "all" || item.dataset.category === category));
                if (!item.hidden)
                    left += 1;
            }
            for (const button of buttons) {
                button.classList.toggle("active", button.dataset.filter === category);
                button.setAttribute("aria-pressed", String(button.dataset.filter === category));
            }
            if (status)
                status.textContent = left === items.length ? `All ${left} are shown.` : `${left} of ${items.length} are shown.`;
        };
        for (const button of buttons)
            button.addEventListener("click", () => { var _a; category = (_a = button.dataset.filter) !== null && _a !== void 0 ? _a : "all"; apply(); });
        search === null || search === void 0 ? void 0 : search.addEventListener("input", apply);
        search === null || search === void 0 ? void 0 : search.addEventListener("keydown", (event) => { if (event.key === "Escape") {
            search.value = "";
            apply();
        } });
        if (search === null || search === void 0 ? void 0 : search.autofocus)
            search.focus();
        apply();
    };
    // Inside data-tabs, whatever has data-tab="x" shows the parts with data-panel="x" and hides the others.
    const tabs = (group) => {
        var _a;
        const panels = Research.all("[data-panel]", group);
        const heads = Research.all("[role=tab]", group);
        const show = (name, focus) => {
            var _a;
            for (const panel of panels)
                panel.hidden = panel.dataset.panel !== name;
            const current = heads.findIndex((head) => head.dataset.tab === name);
            heads.forEach((head, i) => {
                head.classList.toggle("active", i === current);
                head.classList.toggle("done", i < current);
                head.setAttribute("aria-selected", String(i === current));
                head.tabIndex = i === current ? 0 : -1;
            });
            if (focus)
                (_a = heads[current]) === null || _a === void 0 ? void 0 : _a.focus();
        };
        for (const control of Research.all("[data-tab]", group)) {
            control.addEventListener("click", (event) => { event.preventDefault(); show(control.dataset.tab, true); });
            control.addEventListener("keydown", (event) => {
                var _a;
                const step = event.key === "ArrowRight" ? 1 : event.key === "ArrowLeft" ? -1 : 0;
                const at = heads.indexOf(control);
                if (step === 0 || at < 0)
                    return;
                event.preventDefault();
                show((_a = heads[(at + step + heads.length) % heads.length]) === null || _a === void 0 ? void 0 : _a.dataset.tab, true);
            });
        }
        show((_a = heads[0]) === null || _a === void 0 ? void 0 : _a.dataset.tab, false);
    };
    // One milestone, or two next to each other. Those between them are marked.
    const milestones = (group) => {
        const buttons = Research.all("[data-milestone]", group);
        const parts = Research.all("[data-milestone-part]", group);
        const hint = group.querySelector("[data-milestone-hint]");
        let chosen = [];
        const apply = () => {
            buttons.forEach((button, i) => {
                button.classList.toggle("selected", chosen.includes(i));
                button.classList.toggle("range", chosen.length === 2 && i > Math.min(...chosen) && i < Math.max(...chosen));
                button.setAttribute("aria-pressed", String(chosen.includes(i)));
            });
            parts.forEach((part, i) => { part.hidden = chosen.length > 0 && !chosen.includes(i); });
            if (hint)
                hint.hidden = chosen.length > 0;
        };
        buttons.forEach((button, i) => button.addEventListener("click", () => {
            chosen = chosen.includes(i) ? chosen.filter((x) => x !== i) : [...chosen, i].slice(-2);
            apply();
        }));
        apply();
    };
    const copy = (button) => {
        var _a, _b, _c;
        const code = (_c = (_b = (_a = button.parentElement) === null || _a === void 0 ? void 0 : _a.querySelector("pre")) === null || _b === void 0 ? void 0 : _b.textContent) !== null && _c !== void 0 ? _c : "";
        navigator.clipboard.writeText(code).then(() => { button.textContent = "Copied!"; }, () => { button.textContent = "Not allowed"; })
            .then(() => { window.setTimeout(() => { button.textContent = "Copy"; }, 1500); });
    };
    const siteMap = (kind) => {
        const pages = Research.all("[data-page]").map((row) => {
            const [title = "", address = "", description = ""] = [...row.children].map((cell) => { var _a; return ((_a = cell.textContent) !== null && _a !== void 0 ? _a : "").trim(); });
            return { title, url: `https://carcinus.org${address}`, description };
        });
        if (kind === "json")
            Research.save("carcinus-teleodynamic-sitemap.json", "application/json", JSON.stringify({ title: "Carcinus.org Teleodynamic AI Research Site Map", pages }, null, 2));
        else
            Research.save("carcinus-teleodynamic-sitemap.txt", "text/plain", ["Carcinus.org Teleodynamic AI Research Site Map", "", ...pages.map((p) => `${p.title} - ${p.url} - ${p.description}`)].join("\n"));
    };
    const report = (name) => {
        const style = "body{font-family:sans-serif;max-width:800px;margin:2rem auto;padding:1rem;color:#333}table{border-collapse:collapse;width:100%}th,td{border:1px solid #999;padding:4px 6px;text-align:left}th{background:#eee}h2{font-size:14pt;border-bottom:1px solid #999}";
        Research.save(name, "text/html", `<!DOCTYPE html>\n<html lang="en"><head><meta charset="utf-8"><title>Evaluation Report</title><style>${style}</style></head><body>${new XMLSerializer().serializeToString(Research.byId("report"))}</body></html>`);
    };
    const on = (selector, run) => {
        for (const control of Research.all(selector))
            control.addEventListener("click", () => run(control));
    };
    Research.all("[data-script]").forEach((part) => { part.hidden = false; });
    Research.all("[data-filter-for]").forEach(filter);
    Research.all("[data-tabs]").forEach(tabs);
    Research.all("[data-milestones]").forEach(milestones);
    on("[data-copy]", copy);
    on("[data-open]", (control) => { for (const part of Research.all("details", Research.byId("claims")))
        part.open = control.dataset.open === "true"; });
    on("[data-site-map]", (control) => { var _a; return siteMap((_a = control.dataset.siteMap) !== null && _a !== void 0 ? _a : ""); });
    on("[data-print]", () => window.print());
    on("[data-report]", (control) => { var _a; return report((_a = control.dataset.report) !== null && _a !== void 0 ? _a : "evaluation-report.html"); });
})(Research || (Research = {}));
//# sourceMappingURL=research.js.map