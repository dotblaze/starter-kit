import { readFileSync } from 'node:fs';
import { runInNewContext } from 'node:vm';
import { test } from 'node:test';
import assert from 'node:assert/strict';

const source = readFileSync(new URL('../wwwroot/js/appearance.js', import.meta.url), 'utf8');

function browser(saved, systemDark = false, storageBlocked = false) {
    let dark, store, onChange;
    const media = { matches: systemDark, addEventListener: (_, handler) => { onChange = handler; } };
    const listeners = new Map();
    runInNewContext(source, {
        window: { matchMedia: () => media },
        document: {
            documentElement: { classList: { toggle: (_, value) => { dark = value; } } },
            addEventListener: (name, handler) => listeners.set(name, handler),
        },
        localStorage: {
            getItem: () => { if (storageBlocked) throw Error('Blocked'); return saved; },
            setItem: (_, value) => { if (storageBlocked) throw Error('Blocked'); saved = value; },
        },
        Alpine: { store: (_, value) => { store = value; } },
    });
    listeners.get('alpine:init')();
    return {
        get dark() { return dark; },
        get saved() { return saved; },
        get mode() { return store.mode; },
        choose: value => store.set(value),
        system: value => { media.matches = value; onChange(); },
    };
}

test('appearance persists and system changes only affect system mode', () => {
    const app = browser(null, true);
    assert.equal(app.dark, true);
    app.choose('light');
    assert.equal(app.dark, false);
    assert.equal(browser(app.saved, true).dark, false);
    app.system(true);
    assert.equal(app.dark, false);
    app.choose('dark');
    assert.equal(app.dark, true);
    assert.equal(browser(app.saved, false).dark, true);
    app.choose('system');
    app.system(false);
    assert.equal(app.dark, false);
    app.system(true);
    assert.equal(app.dark, true);
    app.choose('invalid');
    assert.equal(app.mode, 'system');
});

test('invalid preferences and unavailable storage keep appearance usable', () => {
    assert.equal(browser('invalid', true).mode, 'system');
    const app = browser(null, false, true);
    app.choose('dark');
    assert.equal(app.dark, true);
    assert.equal(app.mode, 'dark');
});
