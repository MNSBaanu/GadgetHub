// Adding to the cart, shared by the product list and the product page.
(function () {
    var MAX_PER_ORDER = 100; // the API rejects more than this per product
    var hideTimer = null;

    function readCart() {
        return JSON.parse(localStorage.getItem('cartItems')) || [];
    }

    function limitFor(product) {
        return Math.min(MAX_PER_ORDER, Number(product.stock) || 0);
    }

    // Returns how many were added, which is less than asked for when stock runs out.
    function add(product, quantity) {
        var cart = readCart();
        var item = cart.find(function (i) { return String(i.id) === String(product.productId); });
        var before = item ? item.quantity : 0;
        var after = Math.max(before, Math.min(before + quantity, limitFor(product)));
        if (after === before) return 0;

        if (!item) {
            item = {
                id: product.productId,
                name: product.name,
                price: product.price,
                category: product.category,
                description: product.description,
                image: product.imageUrl,
                distributorName: product.distributorName
            };
            cart.push(item);
        }
        item.quantity = after;
        localStorage.setItem('cartItems', JSON.stringify(cart));
        if (typeof window.updateCartCounter === 'function') window.updateCartCounter();
        return after - before;
    }

    function notify(message) {
        var toast = document.getElementById('cartToast');
        if (!toast) {
            toast = document.createElement('div');
            toast.id = 'cartToast';
            toast.className = 'cart-toast';
            toast.setAttribute('role', 'status');
            toast.innerHTML = '<span></span><a href="/Cart">View cart</a>';
            document.body.appendChild(toast);
        }
        toast.querySelector('span').textContent = message;
        toast.classList.add('visible');
        clearTimeout(hideTimer);
        hideTimer = setTimeout(function () { toast.classList.remove('visible'); }, 5000);
    }

    window.CartUI = {
        limitFor: limitFor,
        addAndNotify: function (product, quantity) {
            var added = add(product, quantity);
            notify(added > 0
                ? 'Added ' + (added > 1 ? added + ' × ' : '') + product.name
                : 'You already have all available ' + product.name + ' in your cart');
        }
    };
})();
