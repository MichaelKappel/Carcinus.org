"use strict";
// Starts the monitoring in the browser. The settings stand in the page, and the program comes from errornotifier.com and may arrive later than this one.
(() => {
    const page = window;
    const read = () => {
        var _a;
        try {
            return JSON.parse(((_a = document.getElementById("carcinus-errornotifier-config")) === null || _a === void 0 ? void 0 : _a.textContent) || "{}");
        }
        catch {
            return null;
        }
    };
    const settings = read();
    if (!settings || settings.enabled === false || !settings.projectKey)
        return;
    const start = () => {
        const sdk = page.ErrorNotifier;
        if (typeof (sdk === null || sdk === void 0 ? void 0 : sdk.init) !== "function")
            return false;
        page.CarcinusErrorNotifier = sdk.init(settings);
        return true;
    };
    if (start())
        return;
    let attempts = 0;
    const retry = window.setInterval(() => {
        attempts += 1;
        if (start() || attempts >= 10)
            window.clearInterval(retry);
    }, 250);
})();
//# sourceMappingURL=errornotifier-init.js.map