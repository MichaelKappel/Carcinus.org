"use strict";
(() => {
    var _a;
    const panel = document.getElementById("answer-client");
    const topic = document.querySelector("#answer-topic");
    const run = document.querySelector("#answer-run");
    const cancel = document.getElementById("answer-cancel");
    const status = document.getElementById("answer-status");
    const output = document.getElementById("answer-body");
    const source = document.querySelector("#answer-source");
    if (!panel || !topic || !run || !cancel || !status || !output || !source ||
        !((_a = window.crypto) === null || _a === void 0 ? void 0 : _a.randomUUID) || !window.ReadableStream || !window.TextDecoder)
        return;
    let active;
    const clear = () => {
        status.textContent = output.textContent = "";
        source.hidden = true;
        source.removeAttribute("href");
    };
    topic.addEventListener("change", clear);
    cancel.addEventListener("click", () => active === null || active === void 0 ? void 0 : active.abort());
    window.addEventListener("pagehide", () => active === null || active === void 0 ? void 0 : active.abort());
    panel.hidden = false;
    run.addEventListener("click", async () => {
        var _a, _b, _c, _d;
        if (active)
            return;
        const article = document.getElementById(topic.value);
        const reference = article === null || article === void 0 ? void 0 : article.querySelector("a[data-citation]");
        if (!article || !reference)
            return;
        const controller = active = new AbortController();
        const threadId = crypto.randomUUID(), runId = crypto.randomUUID();
        const timer = window.setTimeout(() => controller.abort(), 10000);
        run.disabled = topic.disabled = true;
        cancel.hidden = false;
        clear();
        status.textContent = "Reading answer…";
        try {
            const response = await fetch("/agent-access/answers/run", {
                method: "POST", credentials: "omit", redirect: "error", referrerPolicy: "no-referrer",
                signal: controller.signal, cache: "no-store",
                headers: { "Content-Type": "application/json", Accept: "text/event-stream" },
                body: JSON.stringify({ threadId, runId, protocolVersion: "1.0", state: {}, tools: [], context: [], forwardedProps: {},
                    messages: [{ id: crypto.randomUUID(), role: "user", content: topic.value }] })
            });
            if (response.status !== 200 || !response.body ||
                ((_b = (_a = response.headers.get("Content-Type")) === null || _a === void 0 ? void 0 : _a.split(";")[0]) === null || _b === void 0 ? void 0 : _b.trim()) !== "text/event-stream") {
                await ((_c = response.body) === null || _c === void 0 ? void 0 : _c.cancel());
                if (response.status === 429) {
                    status.textContent = "Rate limit reached. Read the answers on this page or try again later.";
                    return;
                }
                throw new Error();
            }
            const reader = response.body.getReader();
            const decoder = new TextDecoder("utf-8", { fatal: true });
            const sequence = ["RUN_STARTED", "TEXT_MESSAGE_START", "TEXT_MESSAGE_CONTENT",
                "TEXT_MESSAGE_CONTENT", "TEXT_MESSAGE_END", "RUN_FINISHED"];
            let index = 0, size = 0, buffer = "", messageId = "";
            try {
                for (;;) {
                    const chunk = await reader.read();
                    if (chunk.done)
                        break;
                    size += chunk.value.length;
                    if (size > 16384)
                        throw new Error();
                    buffer += decoder.decode(chunk.value, { stream: true });
                    buffer = buffer.replace(/\r\n/g, "\n");
                    let boundary;
                    while ((boundary = buffer.indexOf("\n\n")) >= 0) {
                        const frame = buffer.slice(0, boundary);
                        buffer = buffer.slice(boundary + 2);
                        if (!frame.startsWith("data: ") || index >= sequence.length)
                            throw new Error();
                        const event = JSON.parse(frame.slice(6));
                        if (event.type !== sequence[index])
                            throw new Error();
                        if (index === 0 || index === 5) {
                            if (event.threadId !== threadId || event.runId !== runId)
                                throw new Error();
                        }
                        else if (index === 1) {
                            if (typeof event.messageId !== "string" || !event.messageId || event.role !== "assistant")
                                throw new Error();
                            messageId = event.messageId;
                        }
                        else if (event.messageId !== messageId)
                            throw new Error();
                        if (index === 2) {
                            if (event.delta !== ((_d = article.querySelector("p")) === null || _d === void 0 ? void 0 : _d.textContent))
                                throw new Error();
                            output.textContent = event.delta;
                        }
                        if (index === 3 && event.delta !== "\n\n" + reference.dataset.citation)
                            throw new Error();
                        index++;
                    }
                }
                if (controller.signal.aborted || index !== sequence.length || buffer + decoder.decode())
                    throw new Error();
            }
            finally {
                await reader.cancel().catch(() => { });
                reader.releaseLock();
            }
            source.href = reference.href;
            source.hidden = false;
            status.textContent = "Answer and source verified against this page.";
        }
        catch {
            clear();
            status.textContent = controller.signal.aborted ? "Request stopped." : "Stream unavailable. Read the answer on this page.";
        }
        finally {
            window.clearTimeout(timer);
            cancel.hidden = true;
            run.disabled = topic.disabled = false;
            active = undefined;
        }
    });
})();
//# sourceMappingURL=profile-answers.js.map