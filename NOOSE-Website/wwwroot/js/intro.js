// true means muted
export async function start(video) {
    try {
        await video.play();
        return false;
    } catch (e) {
        if (e.name !== 'NotAllowedError') { return false; }
    }
    // browsers block sound
    video.muted = true;
    try { await video.play(); } catch (e) { /* ignore */ }
    return true;
}

export function unmute(video) {
    video.muted = false;
    video.currentTime = 0;
    return video.play();
}
