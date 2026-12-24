// Set up event handlers
const reconnectModal = document.getElementById("components-reconnect-modal");
reconnectModal.addEventListener("components-reconnect-state-changed", handleReconnectStateChanged);

const retryButton = document.getElementById("components-reconnect-button");
retryButton.addEventListener("click", retry);

const resumeButton = document.getElementById("components-resume-button");
resumeButton.addEventListener("click", resume);

// Most drops mend themselves in a second or two, so they pass without a word. After that a small note
// sits in the corner, leaving the board in view, and only a long one gets the box over the page.
const NOTE_AFTER_MS = 2000;
const BOX_AFTER_MS = 20000;
let noteTimer, boxTimer;

function handleReconnectStateChanged(event) {
    const state = event.detail.state;
    if (state === "show") {
        stopTimers();
        document.documentElement.dataset.reconnecting = "";
        noteTimer = setTimeout(showNote, NOTE_AFTER_MS);
        boxTimer = setTimeout(showBox, BOX_AFTER_MS);
    } else if (state === "hide") {
        hide();
    } else if (state === "failed") {
        showBox();
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    } else if (state === "paused" || state === "resume-failed") {
        showBox();
    } else if (state === "rejected") {
        location.reload();
    }
}

function stopTimers() {
    clearTimeout(noteTimer);
    clearTimeout(boxTimer);
}

function showNote() {
    if (reconnectModal.open) return;
    reconnectModal.dataset.look = "note";
    reconnectModal.show();
}

function showBox() {
    stopTimers();
    if (reconnectModal.open && reconnectModal.dataset.look === "box") return;
    reconnectModal.close(); // a note can't turn into a modal while it is open
    reconnectModal.dataset.look = "box";
    reconnectModal.showModal();
}

function hide() {
    stopTimers();
    reconnectModal.close();
    // Blazor puts up its "unhandled error" bar for each failed attempt. app.css hides it meanwhile;
    // now that the page is back, there is nothing to report.
    const errorBar = document.getElementById("blazor-error-ui");
    if (errorBar) errorBar.style.display = "none";
    delete document.documentElement.dataset.reconnecting;
}

async function retry() {
    document.removeEventListener("visibilitychange", retryWhenDocumentBecomesVisible);

    try {
        // Reconnect will asynchronously return:
        // - true to mean success
        // - false to mean we reached the server, but it rejected the connection (e.g., unknown circuit ID)
        // - exception to mean we didn't reach the server (this can be sync or async)
        const successful = await Blazor.reconnect();
        if (!successful) {
            // We have been able to reach the server, but the circuit is no longer available.
            // We'll reload the page so the user can continue using the app as quickly as possible.
            const resumeSuccessful = await Blazor.resumeCircuit();
            if (!resumeSuccessful) {
                location.reload();
            } else {
                hide();
            }
        }
    } catch (err) {
        // We got an exception, server is currently unavailable
        document.addEventListener("visibilitychange", retryWhenDocumentBecomesVisible);
    }
}

async function resume() {
    try {
        const successful = await Blazor.resumeCircuit();
        if (!successful) {
            location.reload();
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
