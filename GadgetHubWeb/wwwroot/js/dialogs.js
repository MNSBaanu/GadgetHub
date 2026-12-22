// One styled dialog for every serious question, instead of the browser's plain pop-ups.
(function () {
    function open(options) {
        return new Promise(function (resolve) {
            var dialog = document.createElement('dialog');
            dialog.className = 'app-dialog';
            dialog.setAttribute('aria-labelledby', 'appDialogTitle');
            dialog.innerHTML = '<h2 id="appDialogTitle"></h2><p></p><form method="dialog"></form>';
            dialog.querySelector('h2').textContent = options.title;
            dialog.querySelector('p').textContent = options.message;

            // The safe choice comes first, so it has the focus when the dialog opens
            options.buttons.forEach(function (b) {
                var button = document.createElement('button');
                button.value = b.value;
                button.textContent = b.label;
                button.className = b.danger ? 'app-dialog-danger' : '';
                dialog.querySelector('form').appendChild(button);
            });

            // Escape closes only this dialog, not a window underneath it
            dialog.addEventListener('keydown', function (e) {
                if (e.key === 'Escape') e.stopPropagation();
            });
            dialog.addEventListener('close', function () {
                dialog.remove();
                resolve(dialog.returnValue === 'yes');
            });
            document.body.appendChild(dialog);
            dialog.showModal();
        });
    }

    window.Dialogs = {
        // Resolves to true only when the person presses the action button
        confirm: function (o) {
            return open({
                title: o.title,
                message: o.message,
                buttons: [{ value: 'no', label: o.dismiss || 'Cancel' }, { value: 'yes', label: o.action, danger: true }]
            });
        },
        notice: function (title, message) {
            return open({ title: title, message: message, buttons: [{ value: 'no', label: 'Close' }] });
        }
    };
})();
