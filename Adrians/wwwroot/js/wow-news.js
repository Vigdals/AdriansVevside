(() => {
    const page = document.getElementById("wowNewsPage");
    const filters = page.querySelector("form");
    const interval = Number(page.dataset.refreshSeconds) * 1000;
    const nextRefresh = Date.now() + interval;
    const initialFilters = new URLSearchParams(new FormData(filters)).toString();

    function refreshWhenReady() {
        if (document.hidden || Date.now() < nextRefresh) return;
        if (page.contains(document.activeElement) && document.activeElement.matches("a, button, input, select")) return;
        if (new URLSearchParams(new FormData(filters)).toString() !== initialFilters) return;

        window.location.reload();
    }

    window.setInterval(refreshWhenReady, interval);
    document.addEventListener("visibilitychange", refreshWhenReady);
})();
