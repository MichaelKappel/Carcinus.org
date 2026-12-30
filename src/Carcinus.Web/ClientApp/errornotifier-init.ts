// Starts the monitoring in the browser. The settings stand in the page, and the program comes from errornotifier.com and may arrive later than this one.
((): void => {
  interface ErrorNotifierSdk { init?: (settings: object) => unknown }
  const page = window as unknown as { ErrorNotifier?: ErrorNotifierSdk; CarcinusErrorNotifier?: unknown };

  const read = (): { enabled?: unknown; projectKey?: unknown } | null => {
    try {
      return JSON.parse(document.getElementById("carcinus-errornotifier-config")?.textContent || "{}");
    } catch {
      return null;
    }
  };
  const settings = read();
  if (!settings || settings.enabled === false || !settings.projectKey) return;

  const start = (): boolean => {
    const sdk = page.ErrorNotifier;
    if (typeof sdk?.init !== "function") return false;
    page.CarcinusErrorNotifier = sdk.init(settings);
    return true;
  };
  if (start()) return;

  let attempts = 0;
  const retry = window.setInterval(() => {
    attempts += 1;
    if (start() || attempts >= 10) window.clearInterval(retry);
  }, 250);
})();
