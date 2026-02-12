// Kerbal clock - driven by real UT from game via WebSocket
// Pages call window.updateKspClock(ut) from their onmessage handlers
(function() {
    var el = document.getElementById('kspClock');
    if (!el) return;

    var secPerMinute = 60;
    var secPerHour = 3600;
    var secPerDay = 21600;   // 6-hour Kerbal day
    var secPerYear = secPerDay * 426;

    var lastUt = null;
    var lastUtTime = null;  // Date.now() when lastUt was received
    var mockStart = Date.now();

    function pad(n, len) {
        var s = String(n);
        while (s.length < len) s = '0' + s;
        return s;
    }

    function formatKerbalTime(totalSeconds) {
        var years = Math.floor(totalSeconds / secPerYear);
        var rem = totalSeconds % secPerYear;
        var days = Math.floor(rem / secPerDay);
        rem = rem % secPerDay;
        var hours = Math.floor(rem / secPerHour);
        rem = rem % secPerHour;
        var minutes = Math.floor(rem / secPerMinute);
        var seconds = Math.floor(rem % secPerMinute);

        return 'Year ' + (years + 1) + ', Day ' + (days + 1) + ', ' +
               pad(hours, 2) + ':' + pad(minutes, 2) + ':' + pad(seconds, 2);
    }

    window.updateKspClock = function(ut) {
        lastUt = ut;
        lastUtTime = Date.now();
    };

    function tick() {
        var ut;
        if (lastUt !== null) {
            // Interpolate: add elapsed time since last update
            var elapsed = (Date.now() - lastUtTime) / 1000;
            ut = lastUt + elapsed;
        } else {
            // Fallback: mock counting from page load
            ut = (Date.now() - mockStart) / 1000;
        }
        el.textContent = formatKerbalTime(ut);
    }

    tick();
    setInterval(tick, 1000);
})();
