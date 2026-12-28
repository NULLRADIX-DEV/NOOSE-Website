// loaded with the page: once the server is gone nothing can be fetched
import { funken } from '../../nr/funken.js';

// event handlers
const reconnectModal = document.getElementById("components-reconnect-modal");
reconnectModal.addEventListener("components-reconnect-state-changed", handleReconnectStateChanged);

const retryButton = document.getElementById("components-reconnect-button");
retryButton.addEventListener("click", retry);

const resumeButton = document.getElementById("components-resume-button");
resumeButton.addEventListener("click", resume);

const reloadButton = document.getElementById("components-reload-button");
reloadButton.addEventListener("click", () => location.reload());

const dismissButton = document.getElementById("components-dismiss-button");
dismissButton.addEventListener("click", () => reconnectModal.close());

const stateClasses = [
    "components-reconnect-show",
    "components-reconnect-retrying",
    "components-reconnect-failed",
    "components-reconnect-paused",
    "components-reconnect-resume-failed"
];

// ---- the particles tell the state ----
// long enough to see the line close again
const CLOSING = 450;
let [swarm, opened, leaving] = [null, 0, 0];

function figure() {
    const states = reconnectModal.classList;
    if (states.contains("components-reconnect-rejected")) return "sand";
    if (["failed", "paused", "resume-failed"].some(state => states.contains(`components-reconnect-${state}`))) return "ruhe";
    return "bruch";
}

function paint() {
    if (!reconnectModal.open) {
        swarm?.ende();
        swarm = null;
    } else if (swarm) {
        if (!leaving) swarm.zeig(figure());
    } else {
        swarm = funken(reconnectModal.querySelector("canvas"), figure());
    }
}

new MutationObserver(paint).observe(reconnectModal, { attributes: true, attributeFilter: ["class", "open"] });

function open() {
    clearTimeout(leaving);
    leaving = 0;
    if (reconnectModal.open) return;
    opened = performance.now();
    reconnectModal.showModal();
}

function leave() {
    // over before it was seen
    if (!swarm || performance.now() - opened < 900) {
        reconnectModal.close();
        return;
    }
    swarm.zeig("heil");
    clearTimeout(leaving);
    leaving = setTimeout(() => {
        leaving = 0;
        reconnectModal.close();
    }, CLOSING);
}

// never reload silently — unsaved Protokolle would be lost
function showRejected() {
    document.removeEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    clearTimeout(leaving);
    leaving = 0;
    reconnectModal.classList.remove(...stateClasses);
    reconnectModal.classList.add("components-reconnect-rejected");
    // reopen non-modally so the page behind stays selectable
    reconnectModal.close();
    reconnectModal.show();
}

function handleReconnectStateChanged(event) {
    if (event.detail.state === "show") {
        open();
    } else if (event.detail.state === "hide") {
        leave();
    } else if (event.detail.state === "failed") {
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    } else if (event.detail.state === "rejected") {
        showRejected();
    }
}

async function retry() {
    document.removeEventListener("visibilitychange", retryWhenDocumentBecomesVisible);

    try {
        // true=ok, false=rejected, throws=offline
        const successful = await Blazor.reconnect();
        if (!successful) {
            // try resume
            const resumeSuccessful = await Blazor.resumeCircuit();
            if (!resumeSuccessful) {
                showRejected();
            } else {
                leave();
            }
        }
    } catch (err) {
        // offline
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    }
}

async function resume() {
    try {
        const successful = await Blazor.resumeCircuit();
        if (!successful) {
            showRejected();
        }
    } catch {
        reconnectModal.classList.replace("components-reconnect-paused", "components-reconnect-resume-failed");
    }
}

async function retryWhenDocumentBecomesVisible() {
    if (document.visibilityState === "visible") {
        await retry();
    }
}
