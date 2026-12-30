// How many profiles the public directory shows first. Without an answer the page says so and stays usable.
(async (): Promise<void> => {
  const status = document.getElementById("statSites");
  if (!status) return;
  try {
    const response = await fetch("/api/v2/public/sites?limit=50");
    if (!response.ok) throw new Error("unavailable");
    const result = (await response.json()) as { code?: unknown; data?: { items?: unknown } };
    if (result.code !== "retrieved" || !Array.isArray(result.data?.items)) throw new Error("unavailable");
    status.textContent = `${result.data.items.length} published profiles on the first directory page`;
  } catch {
    status.textContent = "Published profiles: temporarily unavailable";
  }
})();
