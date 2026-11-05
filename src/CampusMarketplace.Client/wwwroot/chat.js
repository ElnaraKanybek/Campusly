// Keeps an open chat current: reload every 20 seconds, but never while the person is typing
// (a reload would throw their draft away) or while the tab is in the background.
(function () {
    var form = document.querySelector('[data-chat-form]');
    if (!form) {
        return;
    }

    var box = form.querySelector('textarea');
    window.setInterval(function () {
        if (document.hidden || (box && box.value.length > 0)) {
            return;
        }

        window.location.reload();
    }, 20000);
})();
