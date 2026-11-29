import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';
import { test } from 'node:test';
import assert from 'node:assert/strict';

const source = readFileSync(new URL('../wwwroot/js/notifications.js', import.meta.url), 'utf8');

function browser({ failure = false } = {}) {
    let receive, submit;
    const children = [];
    const label = { textContent: 'Notify' };
    const button = {
        disabled: false,
        querySelector: selector => selector === '[data-notify-label]' ? label : null,
        set textContent(_) { assert.fail('Updating the whole button would remove its icon'); },
    };
    const form = {
        action: '/users/1/notify',
        querySelector: () => button,
        addEventListener: (_, callback) => { submit = callback; },
    };
    const region = {
        dataset: { broadcastUrl: '/broadcasting' }, children,
        get firstElementChild() { return children[0]; },
        append: toast => children.push(toast),
    };
    const template = { content: { firstElementChild: { cloneNode() {
        const title = {}, message = {};
        const toast = {
            title, message,
            remove() { children.splice(children.indexOf(toast), 1); },
            querySelector(selector) {
                if (selector === '[data-toast-title]') return title;
                if (selector === '[data-toast-message]') return message;
                return { addEventListener: (_, callback) => { toast.dismiss = callback; } };
            },
        };
        return toast;
    } } } };
    runInNewContext(source, {
        document: {
            getElementById: id => id === 'notification-toasts' ? region : template,
            querySelectorAll: () => [form],
        },
        DotBlazeEcho: class {
            ready = Promise.resolve();
            notification(callback) { receive = callback; }
        },
        FormData: class {}, console,
        fetch: async () => ({ ok: !failure, redirected: false, json: async () => ({ message: 'Broadcast sent.' }) }),
    });
    return { children, receive, button, label, submit: () => submit({ preventDefault() {} }) };
}

test('notifications render as text, can be dismissed and keep a bounded stack', () => {
    const app = browser();
    app.receive({ type: 'Other', data: { message: 'ignored' } });
    assert.equal(app.children.length, 0);
    app.receive({ type: 'SampleNotification', data: { title: 'Test', message: '<script>alert(1)</script>' } });
    assert.equal(app.children[0].message.textContent, '<script>alert(1)</script>');
    app.children[0].dismiss();
    assert.equal(app.children.length, 0);
    for (let i = 0; i < 8; i++) app.receive({ type: 'SampleNotification', data: { message: `Message ${i}` } });
    assert.equal(app.children.length, 5);
    assert.equal(app.children[0].message.textContent, 'Message 3');
});

test('Notify reports success or failure without leaving the button disabled', async () => {
    const app = browser();
    await app.submit();
    assert.equal(app.children[0].message.textContent, 'Broadcast sent.');
    assert.equal(app.children[0].title.textContent, 'Notification dispatched');
    assert.equal(app.label.textContent, 'Notify');
    assert.equal(app.button.disabled, false);
    const failed = browser({ failure: true });
    await failed.submit();
    assert.match(failed.children[0].message.textContent, /Could not dispatch/);
    assert.equal(failed.children[0].title.textContent, 'Notification failed');
    assert.equal(failed.label.textContent, 'Notify');
    assert.equal(failed.button.disabled, false);
});
