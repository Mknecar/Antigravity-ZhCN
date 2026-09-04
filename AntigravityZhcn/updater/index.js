const Engine = require('./engine');
const path = require('path');

async function main() {
  const args = process.argv.slice(2);
  const engine = new Engine({
    baseDir: path.resolve(__dirname, '..'),
  });

  if (args.includes('--status')) {
    const install = engine.detector.findInstallation();
    const config = engine.loadConfig();
    const currentHash = engine.detector.getFileSha256(install.asarPath);
    const currentVersion = engine.detector.getExeVersion(install.exePath);

    console.log('\n=== AntigravityZhcn Status ===');
    console.log(`Installation:   ${install.installDir}`);
    console.log(`Version:        ${currentVersion}`);
    console.log(`Current SHA256: ${currentHash}`);
    console.log(`Cached Version: ${config.lastVersion}`);
    console.log(`Original Hash:  ${config.lastOriginalHash}`);
    console.log(`Patched Hash:   ${config.lastPatchedHash}`);
    console.log(`Status:         ${currentHash === config.lastPatchedHash ? 'ZH-CN Active' : 'Unpatched / Original'}`);
    console.log('==============================\n');
    return;
  }

  if (args.includes('--restore')) {
    console.log('\nInitiating manual restore to official original...');
    const install = engine.detector.findInstallation();
    const config = engine.loadConfig();
    const version = config.lastVersion || engine.detector.getExeVersion(install.exePath);
    const backupAsar = path.join(engine.backupsDir, version, 'app.asar.original');

    if (!require('fs').existsSync(backupAsar)) {
      console.error(`Backup not found at: ${backupAsar}`);
      process.exit(1);
    }

    require('fs').copyFileSync(backupAsar, install.asarPath);
    console.log(`Successfully restored official original app.asar from backup: ${version}`);
    return;
  }

  const launch = !args.includes('--no-launch');
  const force = args.includes('--force');
  const noKill = args.includes('--no-kill');

  try {
    const res = await engine.run({ launch, force, noKill });
    if (res && res.success === false) {
      console.error('AntigravityZhcn operation finished with warnings/errors. See updater.log for details.');
      process.exit(1);
    }
  } catch (err) {
    console.error('Fatal execution error:', err.message);
    process.exit(1);
  }
}

main();