// All links and page navigation are server-rendered. Enhance only the current public page.
(() => {
  const grid = document.getElementById("siteGrid");
  const search = document.querySelector<HTMLInputElement>("#profile-search");
  const order = document.querySelector<HTMLSelectElement>("#profile-order");
  const count = document.getElementById("directory-count");
  const tools = document.querySelector<HTMLElement>(".directory-tools");
  const empty = document.getElementById("no-results");
  if (!grid || !search || !order || !count || !tools || !empty || !grid.childElementCount) return;

  const records = Array.from(grid.querySelectorAll("article"), tile => {
    const name = tile.querySelector("h2")?.textContent ?? "";
    const slug = tile.querySelector(".profile-slug")?.textContent ?? "";
    const description = tile.querySelector("p")?.textContent ?? "";
    const date = tile.querySelector("time")?.dateTime ?? "";
    return { tile, name, date, text: [name, slug, description].join(" ").toLowerCase() };
  });

  const filter = (): void => {
    const term = search.value.trim().toLowerCase();
    let visible = 0;
    for (const item of records) {
      item.tile.hidden = !item.text.includes(term);
      if (!item.tile.hidden) visible++;
    }
    count.textContent = term
      ? `${visible} of ${records.length} profiles on this page`
      : `${visible} published profile${visible === 1 ? "" : "s"} on this page`;
    empty.hidden = visible > 0;
  };

  search.addEventListener("input", filter);
  empty.querySelector("button")?.addEventListener("click", () => {
    search.value = "";
    filter();
    search.focus();
  });
  order.addEventListener("change", () => {
    const sorted = records.slice();
    if (order.value === "name") sorted.sort((a,b) => a.name.localeCompare(b.name, "en", { numeric: true }));
    if (order.value === "recent") sorted.sort((a,b) => b.date.localeCompare(a.date));
    grid.append(...sorted.map(item => item.tile));
  });
  const buttons = tools.querySelectorAll<HTMLButtonElement>("[data-view]");
  buttons.forEach(button => button.addEventListener("click", () => {
    grid.classList.toggle("is-list", button.dataset.view === "list");
    buttons.forEach(other => other.setAttribute("aria-pressed", String(other === button)));
  }));
  tools.hidden = false;
  search.closest("label")?.removeAttribute("hidden");
  filter();
})();
