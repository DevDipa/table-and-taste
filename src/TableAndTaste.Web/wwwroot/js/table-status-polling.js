(function () {
    "use strict";

    const badgeClasses = {
        Available: "bg-success-lt",
        Occupied: "bg-orange-lt",
        Reserved: "bg-blue-lt",
        Inactive: "bg-secondary-lt"
    };
    const badgeClassNames = Object.values(badgeClasses);
    let polling = false;

    function statusOf(entry) {
        return entry.status ?? entry.Status;
    }

    function apply(statuses) {
        const byId = new Map();
        statuses.forEach(function (entry) {
            byId.set(entry.id ?? entry.Id, entry);
        });

        document.querySelectorAll("[data-live-table-id]").forEach(function (element) {
            const entry = byId.get(element.dataset.liveTableId);
            if (!entry) {
                return;
            }

            const status = statusOf(entry);
            element.textContent = status;
            badgeClassNames.forEach(function (className) {
                element.classList.remove(className);
            });
            element.classList.add(badgeClasses[status] || badgeClasses.Inactive);
        });

        document.querySelectorAll("[data-live-order-id]").forEach(function (element) {
            const entry = byId.get(element.dataset.liveOrderId);
            if (!entry) {
                return;
            }

            const orderNumber = entry.activeOrderNumber ?? entry.ActiveOrderNumber;
            element.textContent = orderNumber ? "Order #" + orderNumber : "";
            element.style.display = orderNumber ? "" : "none";
        });

        const summary = document.querySelector("[data-live-floor-summary]");
        if (summary) {
            const counts = { Available: 0, Occupied: 0, Reserved: 0 };
            statuses.forEach(function (entry) {
                const status = statusOf(entry);
                if (counts[status] !== undefined) {
                    counts[status] += 1;
                }
            });
            summary.textContent = counts.Available + " available, " + counts.Occupied + " occupied, " + counts.Reserved + " reserved";
        }
    }

    async function refresh() {
        const source = document.getElementById("tt-live-status");
        if (!source || polling || document.visibilityState !== "visible") {
            return;
        }

        polling = true;
        try {
            const response = await fetch(source.dataset.url, {
                headers: { "X-Requested-With": "XMLHttpRequest" }
            });
            if (!response.ok) {
                return;
            }

            const statuses = await response.json();
            if (Array.isArray(statuses)) {
                apply(statuses);
            }
        } catch (error) {
        } finally {
            polling = false;
        }
    }

    window.setInterval(refresh, 15000);
    refresh();
})();
