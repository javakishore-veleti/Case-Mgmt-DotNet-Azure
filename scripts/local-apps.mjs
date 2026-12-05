import { spawn, spawnSync } from "node:child_process";
import { closeSync, mkdirSync, openSync, readFileSync, rmSync, writeFileSync } from "node:fs";
import path from "node:path";
import { setTimeout as delay } from "node:timers/promises";
import { fileURLToPath } from "node:url";

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), "..");
const stateDir = path.join(root, ".local", "apps");
const readyTimeoutMs = 90_000;

const apps = [
  {
    name: "api",
    project: "src/CaseMgmt.Api",
    port: 5080,
    url: "http://localhost:5080",
    health: "http://localhost:5080/health",
  },
  {
    name: "web",
    project: "src/CaseMgmt.Web",
    port: 5081,
    url: "http://localhost:5081",
    health: "http://localhost:5081/health",
  },
];

const command = process.argv[2];

if (command === "start") {
  await startAll();
} else if (command === "stop") {
  await stopAll();
} else if (command === "status") {
  const statuses = await Promise.all(apps.map(describeApp));
  printStatuses(statuses);
  process.exit(statuses.every((status) => status.state === "running") ? 0 : 1);
} else {
  console.error("Usage: node scripts/local-apps.mjs <start|stop|status>");
  process.exit(1);
}

async function startAll() {
  const current = await Promise.all(apps.map(describeApp));
  if (current.every((status) => status.state === "running")) {
    console.log("Local apps are already running.");
    printStatuses(current);
    openBrowser(webUrl());
    return;
  }

  const busy = current.filter((status) => status.pids.length > 0);
  if (busy.length > 0) {
    console.error("A local app port is already in use. Run npm run local:apps:all:stop first.");
    printStatuses(current);
    process.exit(1);
  }

  mkdirSync(stateDir, { recursive: true });
  const started = apps.map(startApp);
  try {
    await Promise.all(started.map((app) => waitUntilReady(app)));
  } catch (error) {
    console.error(error instanceof Error ? error.message : error);
    process.exit(1);
  }

  console.log("Local apps started.");
  printStatuses(await Promise.all(apps.map(describeApp)));
  openBrowser(webUrl());
}

function webUrl() {
  return apps.find((app) => app.name === "web").url;
}

function openBrowser(url) {
  const command = process.platform === "darwin" ? "open" : process.platform === "win32" ? "cmd" : "xdg-open";
  const args = process.platform === "win32" ? ["/c", "start", "", url] : [url];
  const child = spawn(command, args, { detached: true, stdio: "ignore" });
  child.on("error", (error) => {
    console.error(`Could not open ${url}: ${error.message}`);
  });
  child.unref();
  console.log(`Opened ${url}`);
}

function startApp(app) {
  const logPath = path.join(stateDir, `${app.name}.log`);
  const logFd = openSync(logPath, "w");
  const child = spawn("dotnet", ["run", "--project", app.project, "--launch-profile", "http"], {
    cwd: root,
    detached: true,
    stdio: ["ignore", logFd, logFd],
    env: process.env,
  });
  child.unref();
  closeSync(logFd);
  writeFileSync(statePath(app), JSON.stringify({ pid: child.pid, logPath }, null, 2));
  console.log(`Starting ${app.name}. Log: ${path.relative(root, logPath)}`);
  return { ...app, pid: child.pid, logPath };
}

async function waitUntilReady(app) {
  const deadline = Date.now() + readyTimeoutMs;
  while (Date.now() < deadline) {
    if (!isAlive(app.pid)) {
      throw new Error(`${app.name} exited before it was ready. See ${path.relative(root, app.logPath)}`);
    }

    if (await isHealthy(app.health)) {
      return;
    }

    await delay(500);
  }

  throw new Error(`${app.name} did not become ready within ${readyTimeoutMs / 1000}s. See ${path.relative(root, app.logPath)}`);
}

async function stopAll() {
  for (const app of apps) {
    const recordedPid = readRecordedPid(app);
    if (recordedPid !== null) {
      signal(recordedPid, "SIGTERM", true);
    }

    for (const pid of listeningPids(app.port)) {
      signal(pid, "SIGTERM", false);
    }
  }

  const deadline = Date.now() + 10_000;
  while (Date.now() < deadline) {
    const stillListening = apps.flatMap((app) => listeningPids(app.port));
    if (stillListening.length === 0) {
      break;
    }

    await delay(200);
  }

  for (const app of apps) {
    const recordedPid = readRecordedPid(app);
    if (recordedPid !== null && isAlive(recordedPid)) {
      signal(recordedPid, "SIGKILL", true);
    }

    for (const pid of listeningPids(app.port)) {
      signal(pid, "SIGKILL", false);
    }

    rmSync(statePath(app), { force: true });
  }

  const statuses = await Promise.all(apps.map(describeApp));
  console.log(statuses.every((status) => status.state === "stopped") ? "Local apps stopped." : "Some local apps are still running.");
  printStatuses(statuses);
  process.exit(statuses.every((status) => status.state === "stopped") ? 0 : 1);
}

async function describeApp(app) {
  const recordedPid = readRecordedPid(app);
  const pids = listeningPids(app.port);
  const healthy = pids.length > 0 && await isHealthy(app.health);
  return {
    name: app.name,
    url: app.url,
    state: healthy ? "running" : "stopped",
    pids,
    recordedPid: recordedPid !== null && isAlive(recordedPid) ? recordedPid : null,
  };
}

function printStatuses(statuses) {
  for (const status of statuses) {
    const pidText = status.pids.length > 0 ? `pid ${status.pids.join(", ")}` : "no listener";
    console.log(`${status.name.padEnd(4)} ${status.state.padEnd(8)} ${status.url}  ${pidText}`);
  }
}

function statePath(app) {
  return path.join(stateDir, `${app.name}.json`);
}

function readRecordedPid(app) {
  try {
    const record = JSON.parse(readFileSync(statePath(app), "utf8"));
    return Number.isInteger(record.pid) ? record.pid : null;
  } catch {
    return null;
  }
}

function listeningPids(port) {
  const result = spawnSync("lsof", ["-nP", `-iTCP:${port}`, "-sTCP:LISTEN", "-t"], { encoding: "utf8" });
  if (result.status !== 0 || !result.stdout) {
    return [];
  }

  return [...new Set(result.stdout.split("\n").map((line) => Number(line.trim())).filter((pid) => Number.isInteger(pid) && pid > 0))];
}

async function isHealthy(url) {
  try {
    const response = await fetch(url, { signal: AbortSignal.timeout(2000) });
    return response.ok;
  } catch {
    return false;
  }
}

function isAlive(pid) {
  try {
    process.kill(pid, 0);
    return true;
  } catch {
    return false;
  }
}

function signal(pid, signalName, asGroup) {
  try {
    process.kill(asGroup ? -pid : pid, signalName);
  } catch (error) {
    const code = error && typeof error === "object" && "code" in error ? error.code : "";
    if (asGroup && (code === "ESRCH" || code === "EPERM" || code === "EINVAL")) {
      signal(pid, signalName, false);
      return;
    }

    if (code === "ESRCH" || code === "EPERM") {
      return;
    }

    throw error;
  }
}
