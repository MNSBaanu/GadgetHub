document.querySelectorAll('input[type="password"]').forEach(function (input) {
    var wrapper = document.createElement('span');
    wrapper.style.cssText = 'position:relative;display:block;';
    input.parentNode.insertBefore(wrapper, input);
    wrapper.appendChild(input);
    input.style.paddingRight = '3rem';
    input.style.width = '100%';
    input.style.boxSizing = 'border-box';

    var button = document.createElement('button');
    button.type = 'button';
    button.setAttribute('aria-label', 'Show password');
    button.innerHTML = '<i class="fas fa-eye"></i>';
    button.style.cssText = 'position:absolute;right:0.25rem;top:50%;transform:translateY(-50%);width:2.5rem;height:2.5rem;display:flex;align-items:center;justify-content:center;background:none;border:none;padding:0;cursor:pointer;color:#6b7280;font-size:1rem;line-height:1;';
    wrapper.appendChild(button);

    button.addEventListener('click', function () {
        var show = input.type === 'password';
        input.type = show ? 'text' : 'password';
        button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
        button.innerHTML = show ? '<i class="fas fa-eye-slash"></i>' : '<i class="fas fa-eye"></i>';
    });
});
