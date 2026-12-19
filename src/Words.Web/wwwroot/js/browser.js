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
