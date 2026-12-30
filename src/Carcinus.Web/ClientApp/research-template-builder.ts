// The template builder: a sample fills the fields, the fields become a packet, and the packet can be saved. Nothing is sent.
((): void => {
  type Packet = Record<string, unknown>;
  const samples = JSON.parse(Research.byId("sample-packets").textContent ?? "{}") as Record<string, Packet>;
  const texts = ["packetId", "agentSlug", "claimStatus", "reviewerStatus", "caveats"];
  const numbers = ["noOpCount", "blockedActionCount"];
  const objects = ["resourceBudgetSummary", "fastLoopSummary", "slowLoopSummary", "structuralActions", "publicSymbolAnchors", "evidenceLinks"];
  const flags = Research.all<HTMLInputElement>("[id^=flag-]");
  const field = (name: string): HTMLInputElement => Research.byId<HTMLInputElement>(name);

  // Words that are no JSON stay words, so that nobody loses what they typed.
  const parsed = (text: string): unknown => {
    if (!text.trim()) return null;
    try { return JSON.parse(text); } catch { return text; }
  };

  const packet = (): Packet => {
    const values: Packet = { createdUtc: new Date().toISOString() };
    for (const name of texts) values[name] = field(name).value;
    for (const name of numbers) values[name] = Number.parseInt(field(name).value, 10) || 0;
    for (const name of objects) values[name] = parsed(field(name).value);
    values.safetyBoundaryFlags = Object.fromEntries(flags.map((flag) => [flag.id.slice("flag-".length), flag.checked]));
    // In the order of the schema.
    const order = ["packetId", "createdUtc", "agentSlug", "claimStatus", ...objects.slice(0, 4), ...numbers, "publicSymbolAnchors", "reviewerStatus", "safetyBoundaryFlags", "evidenceLinks", "caveats"];
    return Object.fromEntries(order.map((name) => [name, values[name]]));
  };

  const preview = (): void => { Research.byId("live-preview").textContent = JSON.stringify(packet(), null, 2); };

  const fill = (sample: Packet): void => {
    for (const name of [...texts, ...numbers]) field(name).value = String(sample[name] ?? "");
    for (const name of objects) field(name).value = JSON.stringify(sample[name] ?? null, null, 1);
    const raised = sample.safetyBoundaryFlags as Record<string, boolean>;
    for (const flag of flags) flag.checked = raised[flag.id.slice("flag-".length)] === true;
    for (const button of Research.all<HTMLButtonElement>("[data-packet]")) button.disabled = false;
    preview();
  };

  const parts = (from: Packet): { simple: [string, unknown][]; sections: [string, unknown][]; raised: [string, unknown][] } => ({
    simple: ["packetId", "createdUtc", "agentSlug", "claimStatus", "reviewerStatus", ...numbers].map((name) => [name, from[name]]),
    sections: objects.map((name) => [name, from[name]]),
    raised: Object.entries(from.safetyBoundaryFlags as object)
  });
  const madeBy = "Made with the Carcinus.org evaluation packet template builder. Sample data only.";

  const markdown = (from: Packet): string => {
    const { simple, sections, raised } = parts(from);
    const table = (rows: [string, unknown][]): string[] => ["| Field | Value |", "|---|---|", ...rows.map(([name, value]) => `| ${name} | ${String(value).replace(/\|/g, "\\|")} |`)];
    return [`# Evaluation Packet: ${String(from.packetId) || "(unnamed)"}`, "", ...table(simple), "",
      ...sections.flatMap(([name, value]) => [`## ${name}`, "```json", JSON.stringify(value, null, 2), "```", ""]),
      "## safetyBoundaryFlags", ...table(raised), "", "## caveats", String(from.caveats) || "(none)", "", "---", `*${madeBy}*`].join("\n");
  };

  // Everything in the fields may have been typed by somebody, so all of it is written as text.
  const html = (from: Packet): string => {
    const { simple, sections, raised } = parts(from), safe = Research.escape;
    const table = (rows: [string, unknown][]): string => `<table>${rows.map(([name, value]) => `<tr><th>${safe(name)}</th><td>${safe(value)}</td></tr>`).join("")}</table>`;
    const title = `Evaluation Packet: ${safe(from.packetId)}`;
    const style = "body{font-family:sans-serif;max-width:800px;margin:2rem auto;padding:1rem;color:#e6edf3;background:#0a0e14}table{border-collapse:collapse;width:100%}td,th{border:1px solid #21262d;padding:.5rem;text-align:left}pre{background:#0d1117;padding:1rem;overflow-x:auto}";
    return `<!DOCTYPE html>\n<html lang="en"><head><meta charset="utf-8"><title>${title}</title><style>${style}</style></head><body><h1>${title}</h1>${table(simple)}`
      + sections.map(([name, value]) => `<h2>${safe(name)}</h2><pre>${safe(JSON.stringify(value, null, 2))}</pre>`).join("")
      + `<h2>safetyBoundaryFlags</h2>${table(raised)}<h2>caveats</h2><p>${safe(from.caveats || "(none)")}</p><hr><p>${madeBy}</p></body></html>`;
  };

  const kinds: Record<string, [ending: string, type: string, write: (from: Packet) => string]> = {
    json: ["json", "application/json", (from) => JSON.stringify(from, null, 2)],
    markdown: ["md", "text/markdown", markdown],
    html: ["html", "text/html", html]
  };

  Research.byId("profile-select").addEventListener("change", (event) => {
    const sample = samples[(event.target as HTMLSelectElement).value];
    if (sample) fill(sample);
  });
  Research.byId("packet-fields").addEventListener("input", preview);
  for (const button of Research.all("[data-packet]")) {
    button.addEventListener("click", () => {
      const kind = kinds[button.dataset.packet ?? ""], now = packet();
      if (kind) Research.save(`${String(now.packetId).replace(/[^\w.-]+/g, "-") || "evaluation-packet"}.${kind[0]}`, kind[1], kind[2](now));
    });
  }
})();
