// Keeps the hold countdown ticking; the server-rendered text is the fallback when script is off.
(function () {
    var nodes = document.querySelectorAll('time.countdown[data-until]');
    function text(ms) {
        if (ms <= 0) { return 'hold has ended'; }
        var minutes = Math.floor(ms / 60000);
        if (minutes >= 60) { return Math.floor(minutes / 60) + 'h ' + (minutes % 60) + 'm left'; }
        return minutes >= 1 ? minutes + 'm left' : 'less than a minute left';
    }
    function tick() {
        nodes.forEach(function (node) {
            node.textContent = text(new Date(node.getAttribute('data-until')).getTime() - Date.now());
        });
    }
    if (nodes.length) { tick(); setInterval(tick, 30000); }
})();
