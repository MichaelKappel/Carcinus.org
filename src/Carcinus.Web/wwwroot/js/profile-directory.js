"use strict";
// All links and page navigation are server-rendered. Enhance only the current public page.
(() => {
    var _a, _b;
    const grid = document.getElementById("siteGrid");
    const search = document.querySelector("#profile-search");
    const order = document.querySelector("#profile-order");
    const count = document.getElementById("directory-count");
    const tools = document.querySelector(".directory-tools");
    const empty = document.getElementById("no-results");
    if (!grid || !search || !order || !count || !tools || !empty || !grid.childElementCount)
        return;
    const records = Array.from(grid.querySelectorAll("article"), tile => {
        var _a, _b, _c, _d, _e, _f, _g, _h;
        const name = (_b = (_a = tile.querySelector("h2")) === null || _a === void 0 ? void 0 : _a.textContent) !== null && _b !== void 0 ? _b : "";
        const slug = (_d = (_c = tile.querySelector(".profile-slug")) === null || _c === void 0 ? void 0 : _c.textContent) !== null && _d !== void 0 ? _d : "";
        const description = (_f = (_e = tile.querySelector("p")) === null || _e === void 0 ? void 0 : _e.textContent) !== null && _f !== void 0 ? _f : "";
        const date = (_h = (_g = tile.querySelector("time")) === null || _g === void 0 ? void 0 : _g.dateTime) !== null && _h !== void 0 ? _h : "";
        return { tile, name, date, text: [name, slug, description].join(" ").toLowerCase() };
    });
    const filter = () => {
        const term = search.value.trim().toLowerCase();
        let visible = 0;
        for (const item of records) {
            item.tile.hidden = !item.text.includes(term);
            if (!item.tile.hidden)
                visible++;
        }
        count.textContent = term
            ? `${visible} of ${records.length} profiles on this page`
            : `${visible} published profile${visible === 1 ? "" : "s"} on this page`;
        empty.hidden = visible > 0;
    };
    search.addEventListener("input", filter);
    (_a = empty.querySelector("button")) === null || _a === void 0 ? void 0 : _a.addEventListener("click", () => {
        search.value = "";
        filter();
        search.focus();
    });
    order.addEventListener("change", () => {
        const sorted = records.slice();
        if (order.value === "name")
            sorted.sort((a, b) => a.name.localeCompare(b.name, "en", { numeric: true }));
        if (order.value === "recent")
            sorted.sort((a, b) => b.date.localeCompare(a.date));
        grid.append(...sorted.map(item => item.tile));
    });
    const buttons = tools.querySelectorAll("[data-view]");
    buttons.forEach(button => button.addEventListener("click", () => {
        grid.classList.toggle("is-list", button.dataset.view === "list");
        buttons.forEach(other => other.setAttribute("aria-pressed", String(other === button)));
    }));
    tools.hidden = false;
    (_b = search.closest("label")) === null || _b === void 0 ? void 0 : _b.removeAttribute("hidden");
    filter();
})();
//# sourceMappingURL=profile-directory.js.map