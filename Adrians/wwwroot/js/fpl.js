const countdowns = document.querySelectorAll(".fpl-countdown");

function updateCountdowns() {
    const now = Date.now();
    for (const countdown of countdowns) {
        const seconds = Math.floor((Number(countdown.dataset.deadline) - now) / 1000);
        if (seconds <= 0) {
            countdown.textContent = "Event has started";
            continue;
        }
        const days = Math.floor(seconds / 86400);
        const hours = Math.floor(seconds / 3600) % 24;
        const minutes = Math.floor(seconds / 60) % 60;
        countdown.textContent = `${days}d ${hours}h ${minutes}m ${seconds % 60}s`;
        countdown.classList.toggle("text-warning", seconds < 86400);
    }
}

updateCountdowns();
if (countdowns.length > 0) setInterval(updateCountdowns, 1000);
