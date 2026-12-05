(function () {
    var apiBase = document.currentScript && document.currentScript.dataset.api;
    if (!apiBase) return;

    var originalFetch = window.fetch;
    window.fetch = function (input, init) {
        var url = typeof input === 'string' ? input : (input instanceof URL ? input.href : (input && input.url) || '');
        if (url.indexOf(apiBase) === 0) {
            init = Object.assign({}, init);
            var headers = new Headers(init.headers || (input instanceof Request ? input.headers : undefined));
            var sessionId = localStorage.getItem('sessionId');
            var adminSession = localStorage.getItem('adminSession');
            if (sessionId && !headers.has('X-Session-Id')) headers.set('X-Session-Id', sessionId);
            if (adminSession && !headers.has('X-Admin-Session')) headers.set('X-Admin-Session', adminSession);
            init.headers = headers;
        }
        return originalFetch.call(this, input, init);
    };
})();
