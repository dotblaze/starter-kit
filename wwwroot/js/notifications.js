(() => {
    const region = document.getElementById('notification-toasts');
    if (!region) return;
    const template = document.getElementById('notification-toast-template');
    const echo = new DotBlazeEcho({ url: region.dataset.broadcastUrl });
    echo.notification(notification => {
        if (notification.type !== 'SampleNotification' || typeof notification.data?.message !== 'string') return;
        const toast = template.content.firstElementChild.cloneNode(true);
        toast.querySelector('[data-toast-title]').textContent = notification.data.title || 'Notification';
        toast.querySelector('[data-toast-message]').textContent = notification.data.message;
        toast.querySelector('button').addEventListener('click', () => toast.remove());
        // Keep messages until dismissed, with a bounded stack for repeated sample broadcasts.
        if (region.children.length >= 5) region.firstElementChild.remove();
        region.append(toast);
    });
    echo.ready.catch(error => console.error('Live notifications could not connect. Reload to retry.', error));

    document.querySelectorAll('[data-notify-form]').forEach(form => {
        form.addEventListener('submit', async event => {
            event.preventDefault();
            const button = form.querySelector('button');
            const result = form.querySelector('[data-notify-result]');
            if (button.disabled) return;
            button.disabled = true;
            result.textContent = 'Sending…';
            try {
                const response = await fetch(form.action, {
                    method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' },
                });
                if (!response.ok || response.redirected) throw new Error('Request failed');
                const data = await response.json();
                result.textContent = data.message;
            } catch {
                result.textContent = 'Could not send notification. Refresh or try again later.';
            } finally {
                button.disabled = false;
            }
        });
    });
})();
