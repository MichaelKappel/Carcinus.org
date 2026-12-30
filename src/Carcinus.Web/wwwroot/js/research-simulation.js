"use strict";
// The sandbox: four sliders become an invented evaluation packet. Nothing is sent or stored.
(() => {
    const operators = ["split", "merge", "add", "retire", "no-op"];
    const value = (id) => Number(Research.byId(id).value);
    const packet = () => {
        const budget = value("s1"), noOps = value("s2"), changes = value("s3");
        const rejected = Math.round((changes * noOps) / 100);
        const often = noOps > 30;
        return {
            packetId: `sim-${Date.now()}`,
            createdUtc: new Date().toISOString(),
            agentSlug: "simulated-agent",
            claimStatus: "Research hypothesis",
            resourceBudgetSummary: { computeBudget: 1000, consumed: budget * 10, threshold: 0.8, status: budget > 90 ? "CRITICAL" : budget > 75 ? "WARNING" : "OK" },
            fastLoopSummary: { updatesThisPeriod: 30000, avgUpdateMagnitude: 0.0003, convergenceMetric: value("s4") / 100 },
            slowLoopSummary: { proposalsConsidered: changes, noOpRejected: rejected },
            noOpCount: rejected,
            safetyBoundaryFlags: {
                resourceBudgetExceeded: budget > 90, structuralAnomalyDetected: false, noOpFrequencyIncreasing: often,
                evidenceChainBroken: false, claimBoundaryViolated: false, humanReviewRequested: budget > 80 || often
            },
            caveats: "Made by the simulation sandbox. A teaching tool, not real evaluation data."
        };
    };
    const line = (id, ...parts) => {
        Research.byId(id).replaceChildren(...parts.map((part) => {
            const [words, color] = typeof part === "string" ? [part, ""] : part;
            const span = document.createElement("span");
            span.textContent = words;
            if (color) {
                span.style.color = `var(--${color})`;
                span.style.fontWeight = "600";
            }
            return span;
        }));
    };
    const show = () => {
        const now = packet(), budget = value("s1"), changes = value("s3"), flags = now.safetyBoundaryFlags, status = now.resourceBudgetSummary.status;
        Research.byId("v1").textContent = `${budget}%`;
        Research.byId("v2").textContent = `${value("s2")}%`;
        Research.byId("v3").textContent = `${changes} ops/period`;
        Research.byId("v4").textContent = now.fastLoopSummary.convergenceMetric.toFixed(2);
        line("sim-budget", `Resource budget: 1000 units. Consumed: ${budget * 10} (${budget}%). Status: `, [status, status === "OK" ? "green" : status === "WARNING" ? "amber" : "red"]);
        const flag = (name) => [`${name}: ${flags[name] ? "TRUE" : "false"}. `, flags[name] ? "amber" : "green"];
        line("sim-flags", "Safety flags: ", flag("resourceBudgetExceeded"), flag("noOpFrequencyIncreasing"), flag("humanReviewRequested"));
        const scenario = budget > 90 ? ["Critical", "red"] : budget > 75 ? ["Under pressure", "amber"] : changes > 5 ? ["Reorganizing", "purple"] : ["Stable", "green"];
        const drawn = Array.from({ length: changes }, () => operators[Math.floor(Math.random() * operators.length)]);
        line("sim-scenario", "Scenario: ", scenario, `. Operators: ${changes === 0 ? "none" : `${changes} (${drawn.join(", ")})`}. Rejected as No-op: about ${now.noOpCount}.`);
    };
    for (const slider of ["s1", "s2", "s3", "s4"])
        Research.byId(slider).addEventListener("input", show);
    Research.byId("save-scenario").addEventListener("click", () => Research.save("simulated-packet.json", "application/json", JSON.stringify(packet(), null, 2)));
    show();
})();
//# sourceMappingURL=research-simulation.js.map