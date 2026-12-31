window.gradebook = {
    getTheme() {
        return localStorage.getItem('theme') || 'light';
    },

    setTheme(theme) {
        localStorage.setItem('theme', theme);
        document.documentElement.dataset.theme = theme;
    },

    openDialog(dialog) {
        if (!dialog || dialog.open) return;
        const opener = document.activeElement;
        dialog.showModal();
        const first = dialog.querySelector('.modal-body :is(input:not([type=hidden]), select, textarea, button)');
        if (first) first.focus();

        // Escape presses the close button, so Blazor stays in charge of what is on screen.
        dialog.addEventListener('cancel', event => {
            event.preventDefault();
            dialog.querySelector('.dialog-close').click();
        });

        // Put the keyboard back where it was once the dialog is gone.
        new MutationObserver((_, observer) => {
            if (dialog.isConnected) return;
            observer.disconnect();
            if (opener && opener.isConnected) opener.focus();
        }).observe(document.body, { childList: true, subtree: true });
    }
};

// Safari-based views skip buttons and links when pressing Tab unless they have a tabindex.
new MutationObserver(() => {
    document.querySelectorAll('button:not([tabindex]), a[href]:not([tabindex]), input[type=checkbox]:not([tabindex])')
        .forEach(element => element.tabIndex = 0);
}).observe(document.documentElement, { childList: true, subtree: true });

// Close open menus with Escape.
document.addEventListener('keydown', event => {
    if (event.key === 'Escape') document.querySelector('.menu-backdrop')?.click();
});
