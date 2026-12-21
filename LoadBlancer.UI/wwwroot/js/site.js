const dashboard = {
    totalRequests: 0,
    successfulRequests: 0,
    activeFilter: "ALL",
    logs: [],
    isSending: false
};

const elements = {
    endpoint: document.querySelector("#endpoint-select"),
    requestCount: document.querySelector("#request-count"),
    requestDelay: document.querySelector("#request-delay"),
    delayField: document.querySelector("#delay-field"),
    sendButton: document.querySelector("#send-request-button"),
    burstButton: document.querySelector("#burst-button"),
    serverGrid: document.querySelector("#server-grid"),
    eventLog: document.querySelector("#event-log"),
    proxyBadge: document.querySelector("#proxy-badge"),
    total: document.querySelector("#stat-total"),
    success: document.querySelector("#stat-success"),
    healthy: document.querySelector("#stat-healthy")
};

document.addEventListener("DOMContentLoaded", initializeDashboard);

function initializeDashboard() {
    registerEvents();
    updateDelayVisibility();
    addLog("HEALTH", "Dashboard ready. Checking the proxy and three backend servers.");
    refreshStatus();
    window.setInterval(refreshStatus, 4000);
}

function registerEvents() {
    elements.endpoint.addEventListener("change", updateDelayVisibility);
    elements.sendButton.addEventListener("click", sendSelectedTraffic);
    elements.burstButton.addEventListener("click", () => sendTraffic("/api/whoami", 6, 0));

    document.querySelectorAll(".endpoint-button").forEach(button => {
        button.addEventListener("click", () => {
            elements.endpoint.value = button.dataset.endpoint;
            updateDelayVisibility();
            sendSelectedTraffic();
        });
    });

    document.querySelectorAll(".filter-button").forEach(button => {
        button.addEventListener("click", () => {
            dashboard.activeFilter = button.dataset.filter;
            document.querySelectorAll(".filter-button").forEach(item => item.classList.remove("active"));
            document.querySelectorAll(".filter-button").forEach(item => item.setAttribute("aria-pressed", "false"));
            button.classList.add("active");
            button.setAttribute("aria-pressed", "true");
            renderLogs();
        });
    });

    document.querySelector("#clear-log-button").addEventListener("click", () => {
        dashboard.logs = [];
        renderLogs();
    });
}

async function refreshStatus() {
    try {
        const response = await fetch("/dashboard/status");
        if (!response.ok) {
            throw new Error(`Dashboard status returned HTTP ${response.status}.`);
        }

        const status = await response.json();
        renderProxyStatus(status.proxyOnline);
        renderServers(status.servers);
    } catch (error) {
        renderProxyStatus(false);
        renderServers(createOfflineServers());
        addLogOnce("ERROR", `Status check failed: ${error.message}`);
    }
}

function renderProxyStatus(isOnline) {
    elements.proxyBadge.textContent = isOnline ? "PROXY: ONLINE" : "PROXY: OFFLINE";
    elements.proxyBadge.className = isOnline ? "badge badge-good" : "badge badge-bad";
}

function renderServers(servers) {
    const orderedServers = [...servers].sort((first, second) => first.serverId - second.serverId);
    const healthyCount = orderedServers.filter(server => server.isOnline && server.isHealthy).length;
    elements.healthy.textContent = `${healthyCount}/3`;
    elements.serverGrid.innerHTML = orderedServers.map(createServerCard).join("");

    orderedServers.forEach(server => {
        updateTopologyServer(server);
        document.querySelector(`#state-button-${server.serverId}`)?.addEventListener("click", () => {
            const action = server.isHealthy ? "unhealthy" : "healthy";
            changeServerState(server.serverId, action);
        });
        document.querySelector(`#normal-button-${server.serverId}`)?.addEventListener("click", () => {
            changeServerState(server.serverId, "normal");
        });
        document.querySelector(`#delay-button-${server.serverId}`)?.addEventListener("click", () => {
            const delayInput = document.querySelector(`#delay-input-${server.serverId}`);
            setServerDelay(server.serverId, Number(delayInput.value));
        });
    });
}

function createServerCard(server) {
    const state = getServerState(server);
    const cardClass = state === "OFFLINE" || state === "UNHEALTHY"
        ? "is-down"
        : state === "SLOW" ? "is-slow" : "";
    const stateAction = server.isHealthy ? "MARK UNHEALTHY" : "RESTORE HEALTHY";

    return `
        <article class="server-card ${cardClass}">
            <div class="server-card-heading">
                <div><span class="server-index">0${server.serverId}</span> ${escapeHtml(server.serverName)}</div>
                <span class="status-chip">${state}</span>
            </div>
            <div class="server-meta">PORT :${server.port} · DELAY ${server.delayMs} MS</div>
            <div class="server-actions">
                <button id="state-button-${server.serverId}" class="button ${server.isHealthy ? "danger" : ""}" type="button">${stateAction}</button>
                <button id="normal-button-${server.serverId}" class="button" type="button">NORMAL</button>
            </div>
            <div class="delay-control">
                <input id="delay-input-${server.serverId}" type="number" min="1" max="30000" value="${server.delayMs || 2000}" aria-label="WebAPI-${server.serverId} delay in milliseconds" />
                <button id="delay-button-${server.serverId}" class="button" type="button">SET DELAY</button>
            </div>
        </article>`;
}

function updateTopologyServer(server) {
    const node = document.querySelector(`#topology-server-${server.serverId}`);
    if (!node) return;

    const state = getServerState(server);
    node.classList.toggle("is-down", state === "OFFLINE" || state === "UNHEALTHY");
    node.classList.toggle("is-slow", state === "SLOW");
    node.querySelector(".node-state").textContent = state;
}

function getServerState(server) {
    if (!server.isOnline) return "OFFLINE";
    if (!server.isHealthy) return "UNHEALTHY";
    if (server.isSlow) return "SLOW";
    return "HEALTHY";
}

function createOfflineServers() {
    return [1, 2, 3].map(serverId => ({
        serverId,
        serverName: `WebAPI-${serverId}`,
        port: 5000 + serverId,
        isOnline: false,
        isHealthy: false,
        isSlow: false,
        delayMs: 0
    }));
}

function updateDelayVisibility() {
    elements.delayField.classList.toggle("is-hidden", elements.endpoint.value !== "/api/slow");
}

function sendSelectedTraffic() {
    if (!elements.requestCount.reportValidity()) return;
    if (!elements.delayField.classList.contains("is-hidden") && !elements.requestDelay.reportValidity()) return;

    sendTraffic(
        elements.endpoint.value,
        Number(elements.requestCount.value),
        Number(elements.requestDelay.value));
}

async function sendTraffic(endpoint, requestCount, delayMs) {
    if (dashboard.isSending) return;

    dashboard.isSending = true;
    setRequestButtonsDisabled(true);
    addLog("TRAFFIC", `Sending ${requestCount} request(s) to ${endpoint} through :5000.`);

    try {
        const response = await fetch("/dashboard/traffic", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify({ endpoint, requestCount, delayMs })
        });
        const body = await response.json();
        if (!response.ok) {
            throw new Error(body.error || `HTTP ${response.status}`);
        }

        dashboard.totalRequests += body.totalRequests;
        dashboard.successfulRequests += body.successfulRequests;
        updateRequestStats();

        for (const result of body.results) {
            const category = result.isSuccess ? "TRAFFIC" : "ERROR";
            const status = result.statusCode ?? "NO RESPONSE";
            addLog(category, `#${result.requestNumber} ${result.method} ${result.endpoint} → ${result.serverName} · HTTP ${status} · ${result.latencyMs} ms`, result.responseBody);
            animateRequest(result.serverName, result.isSuccess);
            await wait(180);
        }
    } catch (error) {
        addLog("ERROR", `Request failed: ${error.message}`);
    } finally {
        dashboard.isSending = false;
        setRequestButtonsDisabled(false);
        refreshStatus();
    }
}

async function changeServerState(serverId, action) {
    addLog("HEALTH", `Sending ${action.toUpperCase()} command to WebAPI-${serverId}.`);
    await postServerCommand(`/dashboard/servers/${serverId}/${action}`, null);
}

async function setServerDelay(serverId, delayMs) {
    addLog("HEALTH", `Setting WebAPI-${serverId} delay to ${delayMs} ms.`);
    await postServerCommand(`/dashboard/servers/${serverId}/slow`, { delayMs });
}

async function postServerCommand(url, body) {
    try {
        const options = { method: "POST", headers: {} };
        if (body) {
            options.headers["Content-Type"] = "application/json";
            options.body = JSON.stringify(body);
        }

        const response = await fetch(url, options);
        const result = await response.json();
        if (!response.ok) {
            throw new Error(result.error || `HTTP ${response.status}`);
        }

        addLog("HEALTH", result.message);
        await refreshStatus();
    } catch (error) {
        addLog("ERROR", `Server command failed: ${error.message}`);
    }
}

function animateRequest(serverName, isSuccess) {
    const match = /([1-3])$/.exec(serverName);
    if (!match) return;

    const serverId = Number(match[1]);
    const destinationY = { 1: 65, 2: 150, 3: 235 }[serverId];
    const packet = document.querySelector("#request-packet");
    const route = document.querySelector(`#route-${serverId}`);
    route.classList.add("route-active");
    packet.style.fill = isSuccess ? "#7f3aed" : "#ff5577";
    packet.animate([
        { transform: "translate(0, 0)", opacity: 0 },
        { transform: "translate(230px, 0)", opacity: 1, offset: 0.48 },
        { transform: `translate(540px, ${destinationY - 150}px)`, opacity: 1, offset: 0.92 },
        { transform: `translate(540px, ${destinationY - 150}px)`, opacity: 0 }
    ], { duration: 700, easing: "ease-in-out" });
    window.setTimeout(() => route.classList.remove("route-active"), 750);
}

function addLog(category, message, details = "") {
    dashboard.logs.push({
        id: `${Date.now()}-${Math.random()}`,
        time: new Date().toLocaleTimeString([], { hour12: false }),
        category,
        message,
        details
    });
    if (dashboard.logs.length > 200) dashboard.logs.shift();
    renderLogs();
}

function addLogOnce(category, message) {
    const previous = dashboard.logs[dashboard.logs.length - 1];
    if (!previous || previous.message !== message) addLog(category, message);
}

function renderLogs() {
    const visibleLogs = dashboard.logs.filter(log => {
        if (dashboard.activeFilter === "ALL") return true;
        return log.category === dashboard.activeFilter;
    });

    elements.eventLog.innerHTML = visibleLogs.length === 0
        ? '<div class="log-empty">NO EVENTS FOR THIS FILTER</div>'
        : visibleLogs.map(log => `
            <div class="log-entry">
                <span>${escapeHtml(log.time)}</span>
                <strong class="${log.category.toLowerCase()}">[${log.category}]</strong>
                <span>${escapeHtml(log.message)}</span>
                ${log.details ? `<code>${escapeHtml(trimDetails(log.details))}</code>` : ""}
            </div>`).join("");
    elements.eventLog.scrollTop = elements.eventLog.scrollHeight;
}

function updateRequestStats() {
    elements.total.textContent = dashboard.totalRequests;
    elements.success.textContent = dashboard.successfulRequests;
}

function setRequestButtonsDisabled(isDisabled) {
    elements.sendButton.disabled = isDisabled;
    elements.burstButton.disabled = isDisabled;
    elements.sendButton.textContent = isDisabled ? "SENDING..." : "SEND REQUEST";
    elements.sendButton.setAttribute("aria-busy", String(isDisabled));
}

function trimDetails(value) {
    return value.length > 260 ? `${value.substring(0, 260)}…` : value;
}

function escapeHtml(value) {
    const temporary = document.createElement("div");
    temporary.textContent = String(value ?? "");
    return temporary.innerHTML;
}

function wait(milliseconds) {
    return new Promise(resolve => window.setTimeout(resolve, milliseconds));
}
