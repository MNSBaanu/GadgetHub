// The one place that decides how an order's status is named and shown as progress.
(function () {
    var STEPS = ['Processing', 'Confirmed', 'Shipped', 'Delivered'];
    var STOPPED = ['cancelled', 'failed', 'error'];

    function label(status) {
        var s = String(status || '').toLowerCase();
        if (STOPPED.indexOf(s) >= 0) return s === 'cancelled' ? 'Cancelled' : 'Failed';
        // "Received" and the "Pending ..." statuses are internal steps before an order is confirmed.
        return STEPS.find(function (step) { return step.toLowerCase() === s; }) || STEPS[0];
    }

    function stepsHtml(status) {
        var current = STEPS.indexOf(label(status));
        if (current < 0) {
            return '<p class="order-stopped">This order ' + (label(status) === 'Cancelled' ? 'was cancelled.' : 'could not be completed.') + '</p>';
        }
        return '<ol class="order-steps" aria-label="Order progress">' + STEPS.map(function (step, i) {
            var state = i < current ? 'done' : i === current ? 'current' : '';
            return '<li class="' + state + '"' + (i === current ? ' aria-current="step"' : '') + '>' + step + '</li>';
        }).join('') + '</ol>';
    }

    window.OrderStatus = { label: label, stepsHtml: stepsHtml };
})();
