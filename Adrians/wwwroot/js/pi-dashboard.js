const timeElement = document.getElementById("PiClockTime");
const dateElement = document.getElementById("PiClockDate");
const connectionElement = document.getElementById("PiConnectionStatus");

function updateClock() {
    const now = new Date();
    timeElement.textContent = now.toLocaleTimeString("nn-NO", {
        hour: "2-digit", minute: "2-digit", timeZone: "Europe/Oslo"
    });
    const date = now.toLocaleDateString("nn-NO", {
        weekday: "long", day: "numeric", month: "long", timeZone: "Europe/Oslo"
    });
    dateElement.textContent = date.charAt(0).toUpperCase() + date.slice(1);
}

function updateConnectionStatus() {
    connectionElement.textContent = navigator.onLine ? "Tilkopla" : "Ingen nettverk";
    connectionElement.classList.toggle("pi-status-offline", !navigator.onLine);
}

updateClock();
updateConnectionStatus();
setInterval(updateClock, 1000);
setTimeout(() => location.reload(), 5 * 60 * 1000);
window.addEventListener("online", updateConnectionStatus);
window.addEventListener("offline", updateConnectionStatus);
