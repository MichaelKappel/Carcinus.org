"use strict";
const boot = () => {
    const year = document.getElementById("y");
    if (year) {
        year.textContent = new Date().getFullYear().toString();
    }
    document.querySelectorAll("[data-copy]").forEach((btn) => {
        btn.addEventListener("click", async () => {
            var _a;
            const id = btn.dataset.copy;
            if (!id)
                return;
            const el = document.getElementById(id);
            const value = (_a = el === null || el === void 0 ? void 0 : el.textContent) === null || _a === void 0 ? void 0 : _a.trim();
            if (!value)
                return;
            try {
                await navigator.clipboard.writeText(value);
                const old = btn.textContent;
                btn.textContent = "Copied";
                setTimeout(() => (btn.textContent = old !== null && old !== void 0 ? old : "Copy"), 1200);
            }
            catch {
                btn.textContent = "Copy failed";
            }
        });
    });
};
document.addEventListener("DOMContentLoaded", boot);
//# sourceMappingURL=site.js.map