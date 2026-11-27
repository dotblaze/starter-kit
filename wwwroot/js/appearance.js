(() => {
    const media = window.matchMedia('(prefers-color-scheme: dark)');
    let mode = 'system';
    try {
        const saved = localStorage.getItem('dotblaze-appearance');
        if (['light', 'dark', 'system'].includes(saved)) mode = saved;
    } catch {}

    const apply = () => document.documentElement.classList.toggle('dark', mode === 'dark' || (mode === 'system' && media.matches));
    apply();
    media.addEventListener('change', apply);

    document.addEventListener('alpine:init', () => {
        Alpine.store('appearance', {
            mode,
            set(value) {
                if (!['light', 'dark', 'system'].includes(value)) return;
                mode = this.mode = value;
                try { localStorage.setItem('dotblaze-appearance', value); } catch {}
                apply();
            },
        });
    });
})();
