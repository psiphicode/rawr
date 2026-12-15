export function open(dialog) {
    // Blazor handles Escape; prevent the browser closing ahead of its callback.
    dialog.addEventListener('cancel', event => event.preventDefault(), { once: true });
    dialog.showModal();
}

export function close(dialog) {
    // Native close restores focus to the control that opened the modal.
    dialog.close();
}
