const fs = require('fs');
const path = require('path');
const { spawn, execSync } = require('child_process');
const Logger = require('./logger');
const Detector = require('./detector');
const AsarUtil = require('./asar-util');
const Patcher = require('./patcher');

class Engine {
  constructor(options = {}) {
    this.baseDir = options.baseDir || path.resolve(__dirname, '..');
    this.configDir = path.join(this.baseDir, 'config');
    this.configFile = path.join(this.configDir, 'config.json');
    this.backupsDir = path.join(this.baseDir, 'backups');
    this.patchesDir = path.join(this.baseDir, 'patches');
    this.logsDir = path.join(this.baseDir, 'logs');
    this.logFile = path.join(this.logsDir, 'updater.log');

    this.logger = new Logger(this.logFile);
    this.detector = new Detector(options.installDir || null);
    this.asarUtil = new AsarUtil();
    this.patcher = new Patcher({
      dictPath: path.join(__dirname, 'i18n-dict.json'),
      runtimePath: path.join(__dirname, 'dom-i18n-runtime.js'),
    });

    this.patchEngineVersion = '1.0.0';
    this._ensureDirs();
  }

  _ensureDirs() {
    [this.configDir, this.backupsDir, this.patchesDir, this.logsDir].forEach((d) => {
      if (!fs.existsSync(d)) fs.mkdirSync(d, { recursive: true });
    });
  }

  loadConfig() {
    if (!fs.existsSync(this.configFile)) {
      return {
        lastVersion: null,
        lastOriginalHash: null,
        lastPatchedHash: null,
        lastVerifiedTime: null,
        autoLaunch: true,
      };
    }
    try {
      return JSON.parse(fs.readFileSync(this.configFile, 'utf8'));
    } catch (_) {
      return {
        lastVersion: null,
        lastOriginalHash: null,
        lastPatchedHash: null,
        lastVerifiedTime: null,
        autoLaunch: true,
      };
    }
  }

  saveConfig(config) {
    fs.writeFileSync(this.configFile, JSON.stringify(config, null, 2), 'utf8');
  }

  async run(options = {}) {
    const launchAfter = options.launch !== false;
    const forceRepatch = !!options.force;

    this.logger.log('Starting AntigravityZhcn Auto-Maintenance System...');
    const install = this.detector.findInstallation();
    this.logger.log(`Detected installation directory: ${install.installDir}`);

    const currentHash = this.detector.getFileSha256(install.asarPath);
    const currentVersion = this.detector.getExeVersion(install.exePath);

    this.logger.log(`Detected version: ${currentVersion}`);
    this.logger.log(`Current app.asar SHA256: ${currentHash}`);

    const config = this.loadConfig();

    // Fast-path evaluation: Already patched and verified?
    if (!forceRepatch && config.lastVersion === currentVersion && config.lastPatchedHash === currentHash) {
      this.logger.log('Verification: PASS (Version and Patched Hash match cached state)');
      if (launchAfter) {
        return this.launchAntigravity(install);
      }
      return { status: 'pass', version: currentVersion, hash: currentHash };
    }

    // Determine state
    let isVersionChanged = config.lastVersion !== currentVersion;
    let isOriginalRestored = config.lastOriginalHash === currentHash;

    if (isVersionChanged) {
      this.logger.log(`[Version Change] Previous: ${config.lastVersion} -> New: ${currentVersion}`);
    } else if (isOriginalRestored) {
      this.logger.log('[Official Update/Restoration] Detected original unpatched app.asar for current version');
    } else {
      this.logger.log('[Hash Mismatch] Detected modified or updated app.asar');
    }

    // Execute Patch Pipeline
    const result = await this.executePatchPipeline(install, currentVersion, currentHash, config, options);

    if (result.success && launchAfter) {
      this.launchAntigravity(install);
    }
    return result;
  }

  async executePatchPipeline(install, version, originalHash, config, options = {}) {
    // 1. Process protection: Ensure Antigravity is not locking files
    if (!options.noKill && this.detector.isProcessRunning('Antigravity.exe')) {
      this.logger.log('Antigravity is currently running. Requesting termination...');
      try {
        execSync('taskkill /F /IM Antigravity.exe', { stdio: 'ignore' });
      } catch (_) {}
      const exited = this.detector.waitForProcessExit('Antigravity.exe', 10000);
      if (!exited) {
        this.logger.error('Failed to terminate running Antigravity process. Aborting to avoid file corruption.');
        return { success: false, reason: 'process_running' };
      }
    }

    const versionBackupDir = path.join(this.backupsDir, version);
    const backupAsarPath = path.join(versionBackupDir, 'app.asar.original');
    const backupManifestPath = path.join(versionBackupDir, 'manifest.json');

    // 2. Backup official original app.asar
    if (!fs.existsSync(versionBackupDir)) {
      fs.mkdirSync(versionBackupDir, { recursive: true });
    }

    // If backup does not exist or matches original official hash, create/update backup
    if (!fs.existsSync(backupAsarPath)) {
      this.logger.log(`Creating original backup at: ${backupAsarPath}`);
      fs.copyFileSync(install.asarPath, backupAsarPath);
      const manifest = {
        version,
        originalHash,
        backupTime: new Date().toISOString(),
        fileSize: fs.statSync(backupAsarPath).size,
      };
      fs.writeFileSync(backupManifestPath, JSON.stringify(manifest, null, 2), 'utf8');
    }

    // 3. Temporary Unpack and Patch Directory
    const tempDir = path.join(this.baseDir, 'temp_patch_' + Date.now());
    const tempUnpacked = path.join(tempDir, 'unpacked');
    const tempPatchedAsar = path.join(tempDir, 'app.asar.patched');

    try {
      fs.mkdirSync(tempUnpacked, { recursive: true });

      // Unpack
      this.logger.log(`Unpacking app.asar to temporary sandbox: ${tempUnpacked}`);
      await this.asarUtil.extract(install.asarPath, tempUnpacked);

      // Apply intelligent localization patch
      this.logger.log('Applying localization patch...');
      const patchResult = this.patcher.patchUnpacked(tempUnpacked);
      this.logger.log(`Localization: SUCCESS (Patched ${patchResult.patchedFiles.length} files)`);

      // Repack
      this.logger.log('Repacking patched app.asar...');
      await this.asarUtil.pack(tempUnpacked, tempPatchedAsar);

      const patchedHash = this.detector.getFileSha256(tempPatchedAsar);
      this.logger.log(`Patched SHA256: ${patchedHash}`);

      // Verification: Test unpack integrity of patched asar
      this.logger.log('Verifying patched asar integrity...');
      const testVerifyDir = path.join(tempDir, 'verify');
      await this.asarUtil.extract(tempPatchedAsar, testVerifyDir);
      this.logger.log('Verification: PASS');

      // 4. Save Patch Manifest
      const versionPatchDir = path.join(this.patchesDir, version);
      if (!fs.existsSync(versionPatchDir)) {
        fs.mkdirSync(versionPatchDir, { recursive: true });
      }
      const patchManifest = {
        version,
        originalHash,
        patchedHash,
        patchEngineVersion: this.patchEngineVersion,
        status: 'verified',
        timestamp: new Date().toISOString(),
      };
      fs.writeFileSync(
        path.join(versionPatchDir, 'patch-manifest.json'),
        JSON.stringify(patchManifest, null, 2),
        'utf8'
      );

      // 5. Atomic Replace
      const backupSwap = install.asarPath + '.swap_bak';
      try {
        if (fs.existsSync(backupSwap)) fs.unlinkSync(backupSwap);
        fs.renameSync(install.asarPath, backupSwap);
        fs.copyFileSync(tempPatchedAsar, install.asarPath);
        if (fs.existsSync(backupSwap)) fs.unlinkSync(backupSwap);
      } catch (swapErr) {
        this.logger.error('Atomic replacement failed, attempting recovery...', swapErr);
        if (fs.existsSync(backupSwap)) {
          fs.renameSync(backupSwap, install.asarPath);
        } else if (fs.existsSync(backupAsarPath)) {
          fs.copyFileSync(backupAsarPath, install.asarPath);
        }
        throw swapErr;
      }

      // 6. Update config cache
      config.lastVersion = version;
      config.lastOriginalHash = originalHash;
      config.lastPatchedHash = patchedHash;
      config.lastVerifiedTime = new Date().toISOString();
      this.saveConfig(config);

      this.logger.log('Successfully deployed patched app.asar!');
      return { success: true, version, originalHash, patchedHash };

    } catch (err) {
      this.logger.error('Localization pipeline failed! Initiating auto-rollback...', err);
      // Auto Rollback
      if (fs.existsSync(backupAsarPath)) {
        this.logger.log(`Restoring original backup from: ${backupAsarPath}`);
        try {
          fs.copyFileSync(backupAsarPath, install.asarPath);
          this.logger.log('Rollback successful. Restored official English original.');
        } catch (rollbackErr) {
          this.logger.error('Critical rollback failure:', rollbackErr);
        }
      }
      return { success: false, error: err.message };

    } finally {
      // Clean up temporary workspace
      if (fs.existsSync(tempDir)) {
        try {
          fs.rmSync(tempDir, { recursive: true, force: true });
        } catch (_) {}
      }
    }
  }

  launchAntigravity(install) {
    this.logger.log('Launching Antigravity...');
    const child = spawn(install.exePath, [], {
      detached: true,
      stdio: 'ignore',
      cwd: install.installDir,
    });
    child.unref();
    this.logger.log(`Antigravity process launched (PID: ${child.pid}).`);
    return { status: 'launched', pid: child.pid };
  }
}

module.exports = Engine;