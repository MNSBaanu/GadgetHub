document.addEventListener('keydown', function (e) {
    var t = e.target;
    if ((e.key === 'Enter' || e.key === ' ') && t.matches && t.matches('div[tabindex][role="button"], div[tabindex][role="link"]')) {
        if (e.key === ' ' && t.getAttribute('role') === 'link') return;
        e.preventDefault();
        t.click();
    }
    if (e.key === 'Escape') {
        document.querySelectorAll('.modal-overlay').forEach(function (m) {
            if (getComputedStyle(m).display !== 'none') m.click();
        });
    }
});

var hamburger = document.getElementById('hamburger');
if (hamburger) {
    new MutationObserver(function () {
        hamburger.setAttribute('aria-expanded', hamburger.classList.contains('active'));
    }).observe(hamburger, { attributes: true, attributeFilter: ['class'] });
}

var modalOpener = null;
document.querySelectorAll('.modal-overlay').forEach(function (m) {
    new MutationObserver(function () {
        if (getComputedStyle(m).display !== 'none') {
            if (!m.contains(document.activeElement)) {
                modalOpener = document.activeElement;
                var first = m.querySelector('input, select, textarea, button, [href]');
                if (first) first.focus();
            }
        } else if (modalOpener) {
            modalOpener.focus();
            modalOpener = null;
        }
    }).observe(m, { attributes: true, attributeFilter: ['style', 'class'] });
});
