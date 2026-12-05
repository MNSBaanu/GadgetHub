(function () {
    var apiBase = document.currentScript && document.currentScript.dataset.api;
    if (!apiBase) return;

    var CART_KEY = 'cartItems';
    var OWNER_KEY = 'cartOwner';
    var DIRTY_KEY = 'cartDirty';
    var cartUrl = apiBase + '/api/Cart';
    var originalSet = Storage.prototype.setItem;
    var originalRemove = Storage.prototype.removeItem;
    var quiet = false;

    function sessionId() {
        return localStorage.getItem('adminSession') ? null : localStorage.getItem('sessionId');
    }

    function readLocal() {
        try {
            var items = JSON.parse(localStorage.getItem(CART_KEY) || '[]');
            return Array.isArray(items) ? items : [];
        } catch (e) {
            return [];
        }
    }

    function clean(items) {
        return items.filter(function (item) { return item && item.id != null; }).slice(0, 100).map(function (item) {
            var quantity = Math.min(999, Math.max(1, parseInt(item.quantity, 10) || 1));
            return Object.assign({}, item, { quantity: quantity });
        });
    }

    function writeLocal(items) {
        quiet = true;
        originalSet.call(localStorage, CART_KEY, JSON.stringify(items));
        quiet = false;
    }

    function push() {
        if (!sessionId()) return;
        originalSet.call(localStorage, DIRTY_KEY, '1');
        fetch(cartUrl, {
            method: 'PUT',
            keepalive: true,
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(clean(readLocal()))
        }).then(function (response) {
            if (response.ok) originalRemove.call(localStorage, DIRTY_KEY);
        }).catch(function () { });
    }

    function merge(server, local) {
        var byId = {};
        server.concat(local).forEach(function (item) {
            var key = String(item.id);
            var existing = byId[key];
            byId[key] = existing && existing.quantity >= item.quantity ? existing : item;
        });
        return Object.keys(byId).map(function (key) { return byId[key]; });
    }

    function refreshPage() {
        if (typeof window.updateCartCounter === 'function') window.updateCartCounter();
        if (typeof window.loadCartItems === 'function') window.loadCartItems();
    }

    function pull() {
        var sid = sessionId();
        if (!sid) return;
        if (localStorage.getItem(OWNER_KEY) === sid && localStorage.getItem(DIRTY_KEY)) {
            push();
            return;
        }
        fetch(cartUrl).then(function (response) {
            return response.ok ? response.json() : null;
        }).then(function (server) {
            if (!Array.isArray(server)) return;
            var local = readLocal();
            var firstSync = localStorage.getItem(OWNER_KEY) !== sid;
            var result = clean(firstSync ? merge(server, local) : server);
            originalSet.call(localStorage, OWNER_KEY, sid);
            if (JSON.stringify(result) !== JSON.stringify(local)) {
                writeLocal(result);
                refreshPage();
            }
            if (JSON.stringify(result) !== JSON.stringify(clean(server))) push();
        }).catch(function () { });
    }

    Storage.prototype.setItem = function (key) {
        originalSet.apply(this, arguments);
        if (this === localStorage && key === CART_KEY && !quiet) push();
    };

    Storage.prototype.removeItem = function (key) {
        originalRemove.apply(this, arguments);
        if (this !== localStorage) return;
        if (key === CART_KEY && !quiet) {
            push();
        } else if (key === 'sessionId') {
            quiet = true;
            originalRemove.call(localStorage, CART_KEY);
            originalRemove.call(localStorage, OWNER_KEY);
            originalRemove.call(localStorage, DIRTY_KEY);
            quiet = false;
        }
    };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', pull);
    } else {
        pull();
    }
})();
