const boot = (): void => {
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
