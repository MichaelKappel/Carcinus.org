const boot = (): void => {
  const theme = document.querySelector<HTMLButtonElement>(".theme-toggle");
  if (theme) {
    theme.addEventListener("click", () => {
      const root = document.documentElement;
      const next = root.dataset.theme === "light" ? "dark" : "light";
      root.dataset.theme = next;
      // Form pages run no script, so they read the choice from this cookie.
      document.cookie = `carcinus-theme=${next}; path=/; max-age=31536000; samesite=lax`;
      try { localStorage.setItem("carcinus-theme", next); } catch { /* Per-page theme only. */ }
    });
    theme.hidden = false;
  }

  const menu = document.querySelector<HTMLButtonElement>(".nav-toggle");
  const nav = document.getElementById("main-nav");
  if (menu && nav) {
    const expand = (open: boolean): void => {
      nav.classList.toggle("open", open);
      menu.setAttribute("aria-expanded", String(open));
    };
    menu.addEventListener("click", () => expand(!nav.classList.contains("open")));
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && nav.classList.contains("open") && menu.offsetWidth) {
        expand(false);
        menu.focus();
      }
    });
    menu.hidden = false;
  }

  const year = document.getElementById("y");
  if (year) {
    year.textContent = new Date().getFullYear().toString();
  }

  document.querySelectorAll<HTMLButtonElement>("[data-copy]").forEach((btn) => {
    btn.addEventListener("click", async () => {
      const id = btn.dataset.copy;
      if (!id) return;
      const el = document.getElementById(id);
      const value = el?.textContent?.trim();
      if (!value) return;

      try {
        await navigator.clipboard.writeText(value);
        const old = btn.textContent;
        btn.textContent = "Copied";
        setTimeout(() => (btn.textContent = old ?? "Copy"), 1200);
      } catch {
        btn.textContent = "Copy failed";
      }
    });
  });
};

document.addEventListener("DOMContentLoaded", boot);
