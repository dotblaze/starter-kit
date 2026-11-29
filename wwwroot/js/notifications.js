(() => {
    const region = document.getElementById('notification-toasts');
    if (!region) return;
    const template = document.getElementById('notification-toast-template');
    const echo = new DotBlazeEcho({ url: region.dataset.broadcastUrl });
    function showToast(title, message) {
        const toast = template.content.firstElementChild.cloneNode(true);
        toast.querySelector('[data-toast-title]').textContent = title;
        toast.querySelector('[data-toast-message]').textContent = message;
        toast.querySelector('button').addEventListener('click', () => toast.remove());
        // Keep messages until dismissed, with a bounded stack for repeated sample broadcasts.
        if (region.children.length >= 5) region.firstElementChild.remove();
        region.append(toast);
    }
    echo.notification(notification => {
        if (notification.type !== 'SampleNotification' || typeof notification.data?.message !== 'string') return;
        showToast(notification.data.title || 'Notification', notification.data.message);
    });
    echo.ready.catch(error => console.error('Live notifications could not connect. Reload to retry.', error));

    document.querySelectorAll('[data-notify-form]').forEach(form => {
        form.addEventListener('submit', async event => {
            event.preventDefault();
            const button = form.querySelector('button');
            if (button.disabled) return;
            button.disabled = true;
            const label = button.querySelector('[data-notify-label]');
            const originalLabel = label.textContent;
            label.textContent = 'Sending…';
            try {
                const response = await fetch(form.action, {
                    method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' },
                });
                if (!response.ok || response.redirected) throw new Error('Request failed');
                const data = await response.json();
                showToast('Notification dispatched', data.message);
            } catch {
                showToast('Notification failed', 'Could not dispatch notification. Refresh or try again later.');
            } finally {
                label.textContent = originalLabel;
                button.disabled = false;
            }
        });
    });
})();
