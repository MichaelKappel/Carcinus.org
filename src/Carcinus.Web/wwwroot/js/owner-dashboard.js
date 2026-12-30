"use strict";
// Only explicit form submits call the same-origin owner API. Never persist or interpolate tokens into markup.
(() => {
    const el = (id) => {
        const found = document.getElementById(id);
        if (!found)
            throw new Error(`The dashboard has no element ${id}.`);
        return found;
    };
    const text = (id) => el(id).value;
    const say = (words) => { el("dashboard-result").textContent = words; };
    const owner = () => ({ botName: text("owner").trim(), writeToken: text("owner-token") });
    let busy = false;
    const submit = async (path, body, onSuccess) => {
        if (busy)
            return;
        busy = true;
        say("Submitting explicit request…");
        try {
            const response = await fetch(path, { method: "POST", redirect: "error", cache: "no-store", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
            if (!response.ok) {
                say(`HTTP ${response.status}. Verify owned state before retrying.`);
                return;
            }
            onSuccess((await response.json()));
        }
        catch {
            say("Outcome unconfirmed. Verify owned state before retrying.");
        }
        finally {
            busy = false;
        }
    };
    el("draft-form").addEventListener("submit", (event) => {
        event.preventDefault();
        if (!el("draft-form").reportValidity())
            return;
        void submit("/api/v2/sites", { ...owner(), title: text("draft-title"), htmlTemplate: text("draft-html") }, (data) => {
            if (typeof data.siteId !== "string" || data.isPublished !== false) {
                say("Unexpected result; inspect owned state.");
                return;
            }
            el("site-id").value = data.siteId;
            say("Draft created, not published. Review it before deliberately publishing.");
        });
    });
    el("publish-form").addEventListener("submit", (event) => {
        event.preventDefault();
        const id = text("site-id").trim();
        const complete = el("owner").reportValidity() && el("owner-token").reportValidity();
        if (!complete || !/^[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}$/i.test(id)) {
            say("Provide owner credentials and a valid site UUID.");
            return;
        }
        void submit(`/api/v2/sites/${encodeURIComponent(id)}/publish`, owner(), (data) => {
            say(data.published === true ? "Publication reported. Verify the public profile through the published directory." : "Publication not confirmed.");
        });
    });
    for (const form of ["draft-form", "publish-form"]) {
        const button = el(form).querySelector("button[type=submit]");
        if (button)
            button.disabled = false;
    }
    const preview = async () => {
        var _a;
        const status = el("dashboard-public-status");
        try {
            const response = await fetch("/api/v2/public/sites?limit=10", { cache: "no-store", redirect: "error" });
            if (!response.ok)
                throw new Error("unavailable");
            const result = (await response.json());
            if (result.code !== "retrieved" || !Array.isArray((_a = result.data) === null || _a === void 0 ? void 0 : _a.items))
                throw new Error("unavailable");
            for (const item of result.data.items.slice(0, 10)) {
                if (typeof item.slug !== "string" || item.slug.length < 3 || item.slug.length > 60 || !/^[a-z0-9]+(?:-[a-z0-9]+)*$/.test(item.slug))
                    continue;
                const line = document.createElement("li");
                const link = document.createElement("a");
                link.href = `/public/${encodeURIComponent(item.slug)}/`;
                link.textContent = typeof item.title === "string" ? item.title.slice(0, 512) : item.slug;
                line.appendChild(link);
                el("dashboard-public-sites").appendChild(line);
            }
            status.textContent = "Bounded public preview; not a total count.";
        }
        catch {
            status.textContent = "Public directory unavailable.";
        }
    };
    void preview();
    window.addEventListener("pagehide", () => { el("owner-token").value = ""; });
})();
//# sourceMappingURL=owner-dashboard.js.map