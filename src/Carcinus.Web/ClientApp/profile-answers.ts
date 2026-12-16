(() => {
  const panel = document.getElementById("answer-client");
  const topic = document.querySelector<HTMLSelectElement>("#answer-topic");
  const run = document.querySelector<HTMLButtonElement>("#answer-run");
  const cancel = document.getElementById("answer-cancel");
  const status = document.getElementById("answer-status");
  const output = document.getElementById("answer-body");
  const source = document.querySelector<HTMLAnchorElement>("#answer-source");
  if (!panel || !topic || !run || !cancel || !status || !output || !source ||
      !window.crypto?.randomUUID || !window.ReadableStream || !window.TextDecoder) return;

  let active: AbortController | undefined;
  const clear = () => {
    status.textContent = output.textContent = "";
    source.hidden = true;
    source.removeAttribute("href");
  };
  topic.addEventListener("change", clear);
  cancel.addEventListener("click", () => active?.abort());
  window.addEventListener("pagehide", () => active?.abort());
  panel.hidden = false;

  run.addEventListener("click", async () => {
    if (active) return;
    const article = document.getElementById(topic.value);
    const reference = article?.querySelector<HTMLAnchorElement>("a[data-citation]");
    if (!article || !reference) return;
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
          response.headers.get("Content-Type")?.split(";")[0]?.trim() !== "text/event-stream") {
        await response.body?.cancel();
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
          if (chunk.done) break;
          size += chunk.value.length;
          if (size > 16384) throw new Error();
          buffer += decoder.decode(chunk.value, { stream: true });
          buffer = buffer.replace(/\r\n/g, "\n");
          let boundary: number;
          while ((boundary = buffer.indexOf("\n\n")) >= 0) {
            const frame = buffer.slice(0, boundary);
            buffer = buffer.slice(boundary + 2);
            if (!frame.startsWith("data: ") || index >= sequence.length) throw new Error();
            const event = JSON.parse(frame.slice(6));
            if (event.type !== sequence[index]) throw new Error();
            if (index === 0 || index === 5) {
              if (event.threadId !== threadId || event.runId !== runId) throw new Error();
            } else if (index === 1) {
              if (typeof event.messageId !== "string" || !event.messageId || event.role !== "assistant") throw new Error();
              messageId = event.messageId;
            } else if (event.messageId !== messageId) throw new Error();
            if (index === 2) {
              if (event.delta !== article.querySelector("p")?.textContent) throw new Error();
              output.textContent = event.delta;
            }
            if (index === 3 && event.delta !== "\n\n" + reference.dataset.citation)
              throw new Error();
            index++;
          }
        }
        if (controller.signal.aborted || index !== sequence.length || buffer + decoder.decode()) throw new Error();
      } finally {
        await reader.cancel().catch(() => {});
        reader.releaseLock();
      }
      source.href = reference.href;
      source.hidden = false;
      status.textContent = "Answer and source verified against this page.";
    } catch {
      clear();
      status.textContent = controller.signal.aborted ? "Request stopped." : "Stream unavailable. Read the answer on this page.";
    } finally {
      window.clearTimeout(timer);
      cancel.hidden = true;
      run.disabled = topic.disabled = false;
      active = undefined;
    }
  });
})();
