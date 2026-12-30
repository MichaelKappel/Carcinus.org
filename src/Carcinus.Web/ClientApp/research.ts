// Helps on the pages of the research section. Every page is complete without it: lists are shown in full and steps stand below each other.
// What needs a script is marked with data-script and hidden until this one runs.
namespace Research {
  export const all = <T extends HTMLElement = HTMLElement>(selector: string, within: ParentNode = document): T[] => [...within.querySelectorAll<T>(selector)];

  export const byId = <T extends HTMLElement = HTMLElement>(id: string): T => {
    const found = document.getElementById(id);
    if (!found) throw new Error(`The page has no element ${id}.`);
    return found as T;
  };

  export const save = (name: string, type: string, content: string): void => {
    const link = document.createElement("a");
    link.href = URL.createObjectURL(new Blob([content], { type }));
    link.download = name;
    link.click();
    URL.revokeObjectURL(link.href);
  };

  export const escape = (text: unknown): string =>
    String(text).replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");

  // <div data-filter-for="list"> holds a search field, buttons with data-filter and a line that says how many are left. The parts of the list have data-category.
  const filter = (bar: HTMLElement): void => {
    const items = all("[data-category]", byId(bar.dataset.filterFor ?? ""));
    const buttons = all("[data-filter]", bar);
    const search = bar.querySelector("input");
    const status = bar.querySelector("[data-filter-status]");
    let category = "all";
    const apply = (): void => {
      const word = search?.value.trim().toLowerCase() ?? "";
      let left = 0;
      for (const item of items) {
        const text = `${item.textContent ?? ""} ${item.dataset.words ?? ""}`.toLowerCase();
        item.hidden = !(text.includes(word) && (category === "all" || item.dataset.category === category));
        if (!item.hidden) left += 1;
      }
      for (const button of buttons) {
        button.classList.toggle("active", button.dataset.filter === category);
        button.setAttribute("aria-pressed", String(button.dataset.filter === category));
      }
      if (status) status.textContent = left === items.length ? `All ${left} are shown.` : `${left} of ${items.length} are shown.`;
    };
    for (const button of buttons) button.addEventListener("click", () => { category = button.dataset.filter ?? "all"; apply(); });
    search?.addEventListener("input", apply);
    search?.addEventListener("keydown", (event) => { if (event.key === "Escape") { search.value = ""; apply(); } });
    if (search?.autofocus) search.focus();
    apply();
  };

  // Inside data-tabs, whatever has data-tab="x" shows the parts with data-panel="x" and hides the others.
  const tabs = (group: HTMLElement): void => {
    const panels = all("[data-panel]", group);
    const heads = all("[role=tab]", group);
    const show = (name: string | undefined, focus: boolean): void => {
      for (const panel of panels) panel.hidden = panel.dataset.panel !== name;
      const current = heads.findIndex((head) => head.dataset.tab === name);
      heads.forEach((head, i) => {
        head.classList.toggle("active", i === current);
        head.classList.toggle("done", i < current);
        head.setAttribute("aria-selected", String(i === current));
        head.tabIndex = i === current ? 0 : -1;
      });
      if (focus) heads[current]?.focus();
    };
    for (const control of all("[data-tab]", group)) {
      control.addEventListener("click", (event) => { event.preventDefault(); show(control.dataset.tab, true); });
      control.addEventListener("keydown", (event) => {
        const step = event.key === "ArrowRight" ? 1 : event.key === "ArrowLeft" ? -1 : 0;
        const at = heads.indexOf(control);
        if (step === 0 || at < 0) return;
        event.preventDefault();
        show(heads[(at + step + heads.length) % heads.length]?.dataset.tab, true);
      });
    }
    show(heads[0]?.dataset.tab, false);
  };

  // One milestone, or two next to each other. Those between them are marked.
  const milestones = (group: HTMLElement): void => {
    const buttons = all("[data-milestone]", group);
    const parts = all("[data-milestone-part]", group);
    const hint = group.querySelector<HTMLElement>("[data-milestone-hint]");
    let chosen: number[] = [];
    const apply = (): void => {
      buttons.forEach((button, i) => {
        button.classList.toggle("selected", chosen.includes(i));
        button.classList.toggle("range", chosen.length === 2 && i > Math.min(...chosen) && i < Math.max(...chosen));
        button.setAttribute("aria-pressed", String(chosen.includes(i)));
      });
      parts.forEach((part, i) => { part.hidden = chosen.length > 0 && !chosen.includes(i); });
      if (hint) hint.hidden = chosen.length > 0;
    };
    buttons.forEach((button, i) => button.addEventListener("click", () => {
      chosen = chosen.includes(i) ? chosen.filter((x) => x !== i) : [...chosen, i].slice(-2);
      apply();
    }));
    apply();
  };

  const copy = (button: HTMLElement): void => {
    const code = button.parentElement?.querySelector("pre")?.textContent ?? "";
    navigator.clipboard.writeText(code).then(() => { button.textContent = "Copied!"; }, () => { button.textContent = "Not allowed"; })
      .then(() => { window.setTimeout(() => { button.textContent = "Copy"; }, 1500); });
  };

  const siteMap = (kind: string): void => {
    const pages = all("[data-page]").map((row) => {
      const [title = "", address = "", description = ""] = [...row.children].map((cell) => (cell.textContent ?? "").trim());
      return { title, url: `https://carcinus.org${address}`, description };
    });
    if (kind === "json") save("carcinus-teleodynamic-sitemap.json", "application/json", JSON.stringify({ title: "Carcinus.org Teleodynamic AI Research Site Map", pages }, null, 2));
    else save("carcinus-teleodynamic-sitemap.txt", "text/plain", ["Carcinus.org Teleodynamic AI Research Site Map", "", ...pages.map((p) => `${p.title} - ${p.url} - ${p.description}`)].join("\n"));
  };

  const report = (name: string): void => {
    const style = "body{font-family:sans-serif;max-width:800px;margin:2rem auto;padding:1rem;color:#333}table{border-collapse:collapse;width:100%}th,td{border:1px solid #999;padding:4px 6px;text-align:left}th{background:#eee}h2{font-size:14pt;border-bottom:1px solid #999}";
    save(name, "text/html", `<!DOCTYPE html>\n<html lang="en"><head><meta charset="utf-8"><title>Evaluation Report</title><style>${style}</style></head><body>${new XMLSerializer().serializeToString(byId("report"))}</body></html>`);
  };

  const on = (selector: string, run: (control: HTMLElement) => void): void => {
    for (const control of all(selector)) control.addEventListener("click", () => run(control));
  };

  all("[data-script]").forEach((part) => { part.hidden = false; });
  all("[data-filter-for]").forEach(filter);
  all("[data-tabs]").forEach(tabs);
  all("[data-milestones]").forEach(milestones);
  on("[data-copy]", copy);
  on("[data-open]", (control) => { for (const part of all<HTMLDetailsElement>("details", byId("claims"))) part.open = control.dataset.open === "true"; });
  on("[data-site-map]", (control) => siteMap(control.dataset.siteMap ?? ""));
  on("[data-print]", () => window.print());
  on("[data-report]", (control) => report(control.dataset.report ?? "evaluation-report.html"));
}
