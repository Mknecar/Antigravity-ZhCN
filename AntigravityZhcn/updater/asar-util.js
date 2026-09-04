const fs = require('fs');
const path = require('path');
const { execSync } = require('child_process');

class AsarUtil {
  constructor() {
    this.asarCmd = this._resolveAsarCmd();
  }

  _resolveAsarCmd() {
    // Check if asar is directly runnable
    try {
      execSync('asar --version', { stdio: 'ignore' });
      return 'asar';
    } catch (_) {}

    // Check npm global path
    if (process.env.APPDATA) {
      const npmAsar = path.join(process.env.APPDATA, 'npm', 'asar.cmd');
      if (fs.existsSync(npmAsar)) {
        return `"${npmAsar}"`;
      }
    }

    return 'npx asar';
  }

  async extract(asarPath, destDir) {
    if (!fs.existsSync(asarPath)) {
      throw new Error(`Asar archive does not exist: ${asarPath}`);
    }
    if (!fs.existsSync(destDir)) {
      fs.mkdirSync(destDir, { recursive: true });
    }

    const normAsar = path.resolve(asarPath).replace(/\\/g, '/');
    const normDest = path.resolve(destDir).replace(/\\/g, '/');
    execSync(`${this.asarCmd} extract "${normAsar}" "${normDest}"`, { stdio: 'pipe' });

    this.verifyUnpackedDir(destDir);
  }

  async pack(srcDir, destAsarPath) {
    this.verifyUnpackedDir(srcDir);
    const destDir = path.dirname(destAsarPath);
    if (!fs.existsSync(destDir)) {
      fs.mkdirSync(destDir, { recursive: true });
    }

    const normSrc = path.resolve(srcDir).replace(/\\/g, '/');
    const normDest = path.resolve(destAsarPath).replace(/\\/g, '/');
    execSync(`${this.asarCmd} pack "${normSrc}" "${normDest}"`, { stdio: 'pipe' });

    if (!fs.existsSync(destAsarPath) || fs.statSync(destAsarPath).size === 0) {
      throw new Error(`Packaging failed: target asar is missing or empty: ${destAsarPath}`);
    }
  }

  verifyUnpackedDir(dir) {
    const pkgJson = path.join(dir, 'package.json');
    const mainJs = path.join(dir, 'dist', 'main.js');
    if (!fs.existsSync(pkgJson)) {
      throw new Error(`Unpacked directory is missing package.json: ${dir}`);
    }
    if (!fs.existsSync(mainJs)) {
      throw new Error(`Unpacked directory is missing dist/main.js: ${dir}`);
    }
  }

  readPackageJson(dir) {
    const pkgJson = path.join(dir, 'package.json');
    if (!fs.existsSync(pkgJson)) {
      throw new Error(`package.json not found in ${dir}`);
    }
    return JSON.parse(fs.readFileSync(pkgJson, 'utf8'));
  }
}

module.exports = AsarUtil;