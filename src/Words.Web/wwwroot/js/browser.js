// A message rather than a timer: timers are slowed to one a second in a background tab.
export const yielded = () => new Promise(resolve => {
    const channel = new MessageChannel();
    channel.port1.onmessage = () => {
        channel.port1.close();
        resolve();
    };
    channel.port2.postMessage(null);
});

// A frame callback runs just before painting, so the task queued from it runs just after.
// A hidden page gets no frames and has nothing to paint. The timeout covers one hidden, or
// covered by another window, part-way through.
export const painted = () => document.hidden ? yielded() : new Promise(resolve => {
    requestAnimationFrame(() => setTimeout(resolve));
    setTimeout(resolve, 250);
});

export const openDialog = dialog => dialog.showModal();
export const closeDialog = dialog => dialog.close();

// The lock is shared by every tab. Without it two could read the same list, and the later
// write would drop the other's line. A failed read throws, so it never leads to a write.
export const appendLine = (key, line) => {
    const append = () => {
        const stored = localStorage.getItem(key) ?? '';
        const gap = stored === '' || stored.endsWith('\n') ? '' : '\n';
        localStorage.setItem(key, `${stored}${gap}${line}\n`);
    };

    // Locks are only offered over HTTPS and on localhost. Held a moment after writing, because
    // another tab can take the lock before it can see what was written.
    return navigator.locks
        ? navigator.locks.request(key, async () => {
            append();
            await new Promise(resolve => setTimeout(resolve, 50));
        })
        : append();
};
