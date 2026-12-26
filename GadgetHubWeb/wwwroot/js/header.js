// Shows how many items are in the cart, next to the cart icon
function updateCartCounter() {
    const items = JSON.parse(localStorage.getItem('cartItems')) || [];
    const total = items.reduce((sum, item) => sum + (Number(item.quantity) || 1), 0);
    const badge = document.getElementById('cartCount');
    if (!badge) return;
    badge.textContent = total;
    badge.style.display = total ? 'inline-block' : 'none';
}

updateCartCounter();
window.addEventListener('storage', updateCartCounter);
