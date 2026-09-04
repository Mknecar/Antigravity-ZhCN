const fs = require('fs');
const path = require('path');
const { execSync } = require('child_process');

class Patcher {
  constructor(options = {}) {
    this.dictPath = options.dictPath || path.join(__dirname, 'i18n-dict.json');
    this.runtimePath = options.runtimePath || path.join(__dirname, 'dom-i18n-runtime.js');
    this.dict = JSON.parse(fs.readFileSync(this.dictPath, 'utf8'));
  }

  patchUnpacked(unpackedDir) {
    const patchedFiles = [];

    // 1. Patch dist/menu.js
    const menuPath = path.join(unpackedDir, 'dist', 'menu.js');
    if (fs.existsSync(menuPath)) {
      let content = fs.readFileSync(menuPath, 'utf8');
      content = content.replace(/label:\s*'New Window'/g, "label: '新建窗口'");
      content = content.replace(/label:\s*'Docs'/g, "label: '官方文档'");
      content = content.replace(/addItemToSubmenu\(menu,\s*'File'/g, "addItemToSubmenu(menu, '文件'");
      content = content.replace(/addItemToSubmenu\(menu,\s*'Help'/g, "addItemToSubmenu(menu, '帮助'");
      fs.writeFileSync(menuPath, content, 'utf8');
      this._verifyJsSyntax(menuPath);
      patchedFiles.push('dist/menu.js');
    }

    // 2. Patch dist/tray.js
    const trayPath = path.join(unpackedDir, 'dist', 'tray.js');
    if (fs.existsSync(trayPath)) {
      let content = fs.readFileSync(trayPath, 'utf8');
      content = content.replace(
        /\(count > 0 \? `\$\{count\}` : 'No'\)\s*\+\s*' agent'\s*\+\s*\(count === 1 \? '' : 's'\)\s*\+\s*' running'/g,
        "((count > 0 ? `${count}` : '暂无') + ' 个智能体正在运行')"
      );
      fs.writeFileSync(trayPath, content, 'utf8');
      this._verifyJsSyntax(trayPath);
      patchedFiles.push('dist/tray.js');
    }

    // 3. Patch dist/loadingOverlay.js
    const loadingPath = path.join(unpackedDir, 'dist', 'loadingOverlay.js');
    if (fs.existsSync(loadingPath)) {
      let content = fs.readFileSync(loadingPath, 'utf8');
      content = content.replace(/Loading Antigravity/g, '正在加载 Antigravity…');
      fs.writeFileSync(loadingPath, content, 'utf8');
      this._verifyJsSyntax(loadingPath);
      patchedFiles.push('dist/loadingOverlay.js');
    }

    // 4. Patch dist/updater.js
    const updaterPath = path.join(unpackedDir, 'dist', 'updater.js');
    if (fs.existsSync(updaterPath)) {
      let content = fs.readFileSync(updaterPath, 'utf8');
      content = content.replace(/MenuUpdateStep\["CheckForUpdates"\] = "Check for Updates";/g, 'MenuUpdateStep["CheckForUpdates"] = "检查更新";');
      content = content.replace(/MenuUpdateStep\["CheckingForUpdates"\] = "Checking for Updates\.\.\.";/g, 'MenuUpdateStep["CheckingForUpdates"] = "正在检查更新...";');
      content = content.replace(/MenuUpdateStep\["DownloadingUpdate"\] = "Downloading Update\.\.\.";/g, 'MenuUpdateStep["DownloadingUpdate"] = "正在下载更新...";');
      content = content.replace(/MenuUpdateStep\["RestartToUpdate"\] = "Restart to Update";/g, 'MenuUpdateStep["RestartToUpdate"] = "重启以应用更新";');
      content = content.replace(/title:\s*'Check for Updates'/g, "title: '检查更新'");
      content = content.replace(/message:\s*'No updates available'/g, "message: '当前已是最新版本'");
      content = content.replace(/buttons:\s*\['OK'\]/g, "buttons: ['确定']");
      fs.writeFileSync(updaterPath, content, 'utf8');
      this._verifyJsSyntax(updaterPath);
      patchedFiles.push('dist/updater.js');
    }

    // 5. Patch dist/ideInstall/wizardHtml.js
    const wizardPath = path.join(unpackedDir, 'dist', 'ideInstall', 'wizardHtml.js');
    if (fs.existsSync(wizardPath)) {
      let content = fs.readFileSync(wizardPath, 'utf8');
      content = content.replace(/Welcome to the new Antigravity!/g, '欢迎使用全新的 Antigravity！');
      content = content.replace(/Setting up…/g, '正在配置…');
      content = content.replace(/Download the Antigravity IDE/g, '下载 Antigravity IDE 独立编辑器');
      content = content.replace(/Explore the new Antigravity/g, '立即探索全新 Antigravity');
      content = content.replace(
        /Antigravity has been redesigned to put agents first with new capabilities\. If you'd still like a code editor, you can download it as a separate app named <b>Antigravity IDE<\/b>\./g,
        'Antigravity 经过全新升级，以智能体为核心带来前沿开发体验。如需传统的代码编辑器，可单独下载 <b>Antigravity IDE</b> 专属客户端。'
      );
      fs.writeFileSync(wizardPath, content, 'utf8');
      this._verifyJsSyntax(wizardPath);
      patchedFiles.push('dist/ideInstall/wizardHtml.js');
    }

    // 6. Patch dist/preload.js (Inject runtime DOM translation)
    const preloadPath = path.join(unpackedDir, 'dist', 'preload.js');
    if (fs.existsSync(preloadPath)) {
      let preloadContent = fs.readFileSync(preloadPath, 'utf8');
      let runtimeTemplate = fs.readFileSync(this.runtimePath, 'utf8');
      const injectedRuntime = runtimeTemplate.replace('__ZHCN_DICT_PLACEHOLDER__', JSON.stringify(this.dict));

      // Append or cleanly replace existing injected block
      const marker = '// === AntigravityZhcn Injected Runtime ===';
      if (preloadContent.includes(marker)) {
        preloadContent = preloadContent.substring(0, preloadContent.indexOf(marker)).trimEnd() + '\n\n' + marker + '\n' + injectedRuntime;
      } else {
        preloadContent += '\n\n' + marker + '\n' + injectedRuntime;
      }
      fs.writeFileSync(preloadPath, preloadContent, 'utf8');
      this._verifyJsSyntax(preloadPath);
      patchedFiles.push('dist/preload.js');
    }

    return {
      success: true,
      patchedFiles,
    };
  }

  _verifyJsSyntax(filePath) {
    try {
      execSync(`node -c "${filePath}"`, { stdio: 'pipe' });
    } catch (err) {
      throw new Error(`Syntax verification failed for patched file ${filePath}: ${err.message}`);
    }
  }
}

module.exports = Patcher;