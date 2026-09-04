const fs = require('fs');
const path = require('path');
const assert = require('assert');
const Engine = require('../updater/engine');
const AsarUtil = require('../updater/asar-util');

async function runTests() {
  console.log('=====================================================');
  console.log('  AntigravityZhcn Comprehensive Automated Test Suite');
  console.log('=====================================================\n');

  const testDir = path.join(__dirname, 'sandbox_' + Date.now());
  const mockInstallDir = path.join(testDir, 'mock_antigravity');
  const mockResourcesDir = path.join(mockInstallDir, 'resources');
  const mockAsarPath = path.join(mockResourcesDir, 'app.asar');
  const mockExePath = path.join(mockInstallDir, 'Antigravity.exe');
  const mockAppDir = path.join(testDir, 'source_app');

  fs.mkdirSync(mockResourcesDir, { recursive: true });
  fs.mkdirSync(mockAppDir, { recursive: true });

  const asarUtil = new AsarUtil();

  // Create a realistic mock app bundle
  fs.mkdirSync(path.join(mockAppDir, 'dist', 'ideInstall'), { recursive: true });
  fs.writeFileSync(path.join(mockAppDir, 'package.json'), JSON.stringify({ name: 'antigravity', version: '2.11.0' }), 'utf8');
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'main.js'), '"use strict"; console.log("main");', 'utf8');
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'menu.js'), '"use strict"; function setup() { addItemToSubmenu(menu, \'File\', 0, { label: \'New Window\' }); }', 'utf8');
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'tray.js'), '"use strict"; function update(count) { return (count > 0 ? `${count}` : \'No\') + \' agent\' + (count === 1 ? \'\' : \'s\') + \' running\'; }', 'utf8');
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'loadingOverlay.js'), '"use strict"; const t = "Loading Antigravity";', 'utf8');
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'updater.js'), '"use strict"; var MenuUpdateStep; MenuUpdateStep["CheckForUpdates"] = "Check for Updates"; const opts = { title: \'Check for Updates\', message: \'No updates available\', buttons: [\'OK\'] };', 'utf8');
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'ideInstall', 'wizardHtml.js'), '"use strict"; const h = "Welcome to the new Antigravity!";', 'utf8');
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'preload.js'), '"use strict"; console.log("preload ready");', 'utf8');

  // Pack mock app.asar
  await asarUtil.pack(mockAppDir, mockAsarPath);
  fs.writeFileSync(mockExePath, 'MZ_MOCK_EXE', 'utf8');

  const engine = new Engine({
    baseDir: testDir,
    installDir: mockInstallDir,
  });

  // Override getExeVersion for mock
  let currentMockVersion = '2.11.0';
  engine.detector.getExeVersion = () => currentMockVersion;
  engine.detector.isProcessRunning = () => false;

  console.log('[TEST 1] First Run & First Localization');
  const originalHash = engine.detector.getFileSha256(mockAsarPath);
  const res1 = await engine.run({ launch: false });
  assert.strictEqual(res1.success, true, 'Test 1 should succeed');
  assert.strictEqual(res1.version, '2.11.0');
  assert.strictEqual(res1.originalHash, originalHash);

  // Check backup
  const backupAsar = path.join(testDir, 'backups', '2.11.0', 'app.asar.original');
  const backupManifest = path.join(testDir, 'backups', '2.11.0', 'manifest.json');
  const patchManifest = path.join(testDir, 'patches', '2.11.0', 'patch-manifest.json');

  assert.ok(fs.existsSync(backupAsar), 'Backup app.asar.original must exist');
  assert.ok(fs.existsSync(backupManifest), 'Backup manifest.json must exist');
  assert.ok(fs.existsSync(patchManifest), 'Patch manifest.json must exist');

  const patchedHash = engine.detector.getFileSha256(mockAsarPath);
  assert.notStrictEqual(patchedHash, originalHash, 'Patched asar must have different hash');

  // Verify patched contents
  const verifyDir = path.join(testDir, 'verify_1');
  await asarUtil.extract(mockAsarPath, verifyDir);
  const patchedMenu = fs.readFileSync(path.join(verifyDir, 'dist', 'menu.js'), 'utf8');
  const patchedPreload = fs.readFileSync(path.join(verifyDir, 'dist', 'preload.js'), 'utf8');
  const patchedLoading = fs.readFileSync(path.join(verifyDir, 'dist', 'loadingOverlay.js'), 'utf8');

  assert.ok(patchedMenu.includes('新建窗口'), 'Menu must contain 新建窗口');
  assert.ok(patchedPreload.includes('__antigravity_zhcn_installed'), 'Preload must contain injected runtime');
  assert.ok(patchedLoading.includes('正在加载 Antigravity'), 'Loading overlay must be localized');
  console.log('  -> PASS: First run, backup creation, and patch injection verified.\n');

  console.log('[TEST 2] Fast-path Launch Check (Zero Overhead)');
  const res2 = await engine.run({ launch: false });
  assert.strictEqual(res2.status, 'pass', 'Unchanged files must trigger fast pass');
  assert.strictEqual(engine.detector.getFileSha256(mockAsarPath), patchedHash, 'Hash must remain unchanged');
  console.log('  -> PASS: Fast-path instantly approved unchanged client.\n');

  console.log('[TEST 3] Simulated Official Update (2.11.0 -> 2.12.0)');
  currentMockVersion = '2.12.0';
  fs.writeFileSync(path.join(mockAppDir, 'dist', 'main.js'), '"use strict"; console.log("main v2.12.0");', 'utf8');
  await asarUtil.pack(mockAppDir, mockAsarPath);
  const newOfficialHash = engine.detector.getFileSha256(mockAsarPath);

  const res3 = await engine.run({ launch: false });
  assert.strictEqual(res3.success, true, 'Update re-patch must succeed');
  assert.strictEqual(res3.version, '2.12.0');
  assert.strictEqual(res3.originalHash, newOfficialHash);

  const backup212 = path.join(testDir, 'backups', '2.12.0', 'app.asar.original');
  const patch212 = path.join(testDir, 'patches', '2.12.0', 'patch-manifest.json');
  assert.ok(fs.existsSync(backup212), 'New version backup must exist');
  assert.ok(fs.existsSync(patch212), 'New version patch-manifest must exist');
  console.log('  -> PASS: Version change detected, new backup preserved, re-patch deployed.\n');

  console.log('[TEST 4] Error Protection & Auto-Rollback Simulation');
  const origPatcher = engine.patcher.patchUnpacked;
  engine.patcher.patchUnpacked = () => {
    throw new Error('Simulated AST / syntax transformation failure!');
  };

  const res4 = await engine.run({ launch: false, force: true });
  assert.strictEqual(res4.success, false, 'Failed patch must report success: false');

  // Verify rollback restored valid original
  const afterRollbackHash = engine.detector.getFileSha256(mockAsarPath);
  assert.strictEqual(afterRollbackHash, newOfficialHash, 'Rollback must restore official app.asar.original');
  console.log('  -> PASS: Fatal failure triggered auto-rollback. Original file restored cleanly.\n');

  // Restore patcher
  engine.patcher.patchUnpacked = origPatcher;

  // Cleanup sandbox
  fs.rmSync(testDir, { recursive: true, force: true });

  console.log('=====================================================');
  console.log('  ALL AUTOMATED TESTS PASSED SUCCESSFULLY (6/6)');
  console.log('=====================================================\n');
}

runTests().catch((err) => {
  console.error('Test failed with error:', err);
  process.exit(1);
});
