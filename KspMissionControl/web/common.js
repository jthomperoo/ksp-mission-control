// Shared utilities and WebSocket connection for all KSP Mission Control pages
// Load order: common.js, clock.js, camera-panel.js, then inline <script>

// --- Utility functions ---

function formatMET(totalSeconds) {
    var hours = Math.floor(totalSeconds / 3600);
    var rem = totalSeconds % 3600;
    var minutes = Math.floor(rem / 60);
    var seconds = Math.floor(rem % 60);
    function pad(n, len) { var s = String(n); while (s.length < len) s = '0' + s; return s; }
    return 'T+ ' + pad(hours, 3) + ':' + pad(minutes, 2) + ':' + pad(seconds, 2);
}

function formatNum(val, decimals) {
    if (val === undefined || val === null) return '-';
    return Number(val).toLocaleString(undefined, {
        minimumFractionDigits: decimals,
        maximumFractionDigits: decimals
    });
}

function formatTime(seconds) {
    if (seconds === undefined || seconds === null) return '-';
    var s = Math.abs(Math.round(seconds));
    var d = Math.floor(s / 86400); s -= d * 86400;
    var h = Math.floor(s / 3600); s -= h * 3600;
    var m = Math.floor(s / 60); s -= m * 60;
    var parts = [];
    if (d > 0) parts.push(d + 'd');
    if (h > 0 || d > 0) parts.push(h + 'h');
    parts.push(m + 'm');
    parts.push(s + 's');
    return parts.join(' ');
}

// --- WebSocket connection + status management ---

(function() {
    var statusEl = document.getElementById('status');
    var dot = document.getElementById('statusDot');
    const protocol = location.protocol === "https:" ? "wss:" : "ws:";
    const ws = new WebSocket(`${protocol}//${location.host}`);
    window.ws = ws;

    ws.onopen = function() {
        statusEl.textContent = 'Connected';
        dot.className = 'status-dot connected';
        if (window.onWsOpen) window.onWsOpen();
    };

    ws.onclose = function() {
        statusEl.textContent = 'Disconnected';
        dot.className = 'status-dot disconnected';
        if (window.onWsClose) window.onWsClose();
    };

    ws.onmessage = function(e) {
        var d = JSON.parse(e.data);
        if (d.ut !== undefined && window.updateKspClock) window.updateKspClock(d.ut);
        if (window.updateCameraPanel) window.updateCameraPanel(d);
        if (window.onTelemetry) window.onTelemetry(d);
    };
})();
