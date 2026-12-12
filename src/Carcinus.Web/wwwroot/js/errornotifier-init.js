(function (window, document) {
    "use strict";

    var configElement = document.getElementById("carcinus-errornotifier-config");
    if (!configElement) {
        return;
    }

    var config;
    try {
        config = JSON.parse(configElement.textContent || "{}");
    } catch (error) {
        return;
    }

    if (!config || config.enabled === false || !config.projectKey) {
        return;
    }

    function initialize() {
        if (!window.ErrorNotifier || typeof window.ErrorNotifier.init !== "function") {
            return false;
        }

        var client = window.ErrorNotifier.init(config);
        window.CarcinusErrorNotifier = client;
        return true;
    }

    if (initialize()) {
        return;
    }

    var attempts = 0;
    var retry = window.setInterval(function () {
        attempts += 1;
        if (initialize() || attempts >= 10) {
            window.clearInterval(retry);
        }
    }, 250);
})(window, document);
