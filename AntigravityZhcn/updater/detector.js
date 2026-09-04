const fs = require('fs');
const path = require('path');
const crypto = require('crypto');
const { execSync } = require('child_process');

class Detector {
  constructor(customInstallDir = null) {
    this.customInstallDir = customInstallDir;
  }

  findInstallation() {
    const candidates = [];
    if (this.customInstallDir) {
      candidates.push(this.customInstallDir);
    }
    if (process.env.ANTIGRAVITY_PATH) {
      candidates.push(process.env.ANTIGRAVITY_PATH);
    }
    if (process.env.LOCALAPPDATA) {
      candidates.push(path.join(process.env.LOCALAPPDATA, 'Programs', 'antigravity'));
      candidates.push(path.join(process.env.LOCALAPPDATA, 'antigravity'));
    }
    if (process.env.ProgramFiles) {
      candidates.push(path.join(process.env.ProgramFiles, 'Antigravity'));
      candidates.push(path.join(process.env.ProgramFiles, 'antigravity'));
    }
    if (process.env['ProgramFiles(x86)']) {
      candidates.push(path.join(process.env['ProgramFiles(x86)'], 'Antigravity'));
      candidates.push(path.join(process.env['ProgramFiles(x86)'], 'antigravity'));
    }

    for (const dir of candidates) {
      const exePath = path.join(dir, 'Antigravity.exe');
      const asarPath = path.join(dir, 'resources', 'app.asar');
      if (fs.existsSync(exePath) && fs.existsSync(asarPath)) {
        return {
          installDir: dir,
          exePath,
          asarPath,
          resourcesDir: path.join(dir, 'resources'),
        };
      }
    }

    throw new Error('Could not find valid Antigravity installation. Checked candidates:\n' + candidates.join('\n'));
  }

  getFileSha256(filePath) {
    if (!fs.existsSync(filePath)) {
      throw new Error(`File does not exist: ${filePath}`);
    }
    const buffer = fs.readFileSync(filePath);
    return crypto.createHash('sha256').update(buffer).digest('hex').toUpperCase();
  }

  getExeVersion(exePath) {
    try {
      const psCmd = `(Get-Item "${exePath}").VersionInfo.ProductVersion`;
      const out = execSync(`powershell -NoProfile -Command "${psCmd}"`, { encoding: 'utf8' }).trim();
      if (out) return out;
    } catch (_) {}
    return 'unknown';
  }

  isProcessRunning(processName = 'Antigravity.exe') {
    try {
      const output = execSync(`tasklist /FI "IMAGENAME eq ${processName}" /NH`, { encoding: 'utf8' });
      return output.toLowerCase().includes(processName.toLowerCase());
    } catch (_) {
      return false;
    }
  }

  waitForProcessExit(processName = 'Antigravity.exe', maxWaitMs = 15000) {
    const startTime = Date.now();
    while (this.isProcessRunning(processName)) {
      if (Date.now() - startTime > maxWaitMs) {
        return false;
      }
      // Busy wait 500ms
      const end = Date.now() + 500;
      while (Date.now() < end) {}
    }
    return true;
  }
}

module.exports = Detector;