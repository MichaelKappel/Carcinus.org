"use strict";
// Loaded before the styles, so that a page does not first show itself in the wrong colours.
try {
    if (localStorage.getItem("carcinus-theme") === "light") {
        document.documentElement.dataset.theme = "light";
    }
}
catch {
    /* A blocked preference store leaves the default theme usable. */
}
//# sourceMappingURL=theme.js.map