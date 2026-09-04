const fs = require('fs');
const path = require('path');

class Logger {
  constructor(logFilePath) {
    this.logFilePath = logFilePath;
    const dir = path.dirname(logFilePath);
    if (!fs.existsSync(dir)) {
      fs.mkdirSync(dir, { recursive: true });
    }
  }

  _timestamp() {
    const now = new Date();
    const pad = (n) => String(n).padStart(2, '0');
    const yyyy = now.getFullYear();
    const mm = pad(now.getMonth() + 1);
    const dd = pad(now.getDate());
    const hh = pad(now.getHours());
    const min = pad(now.getMinutes());
    const ss = pad(now.getSeconds());
    return `${yyyy}-${mm}-${dd} ${hh}:${min}:${ss}`;
  }

  log(message) {
    const ts = this._timestamp();
    const line = `[${ts}] ${message}\n`;
    process.stdout.write(line);
    try {
      fs.appendFileSync(this.logFilePath, line, 'utf8');
    } catch (e) {
      console.error('Failed to append log:', e.message);
    }
  }

  event(header, details = {}) {
    const ts = this._timestamp();
    let block = `\n[${ts}] === ${header} ===\n`;
    for (const [k, v] of Object.entries(details)) {
      block += `  ${k}: ${v}\n`;
    }
    process.stdout.write(block);
    try {
      fs.appendFileSync(this.logFilePath, block, 'utf8');
    } catch (e) {
      console.error('Failed to append log block:', e.message);
    }
  }

  error(message, errorObj) {
    const ts = this._timestamp();
    let errStr = `[${ts}] [ERROR] ${message}\n`;
    if (errorObj) {
      errStr += `  Details: ${errorObj.stack || errorObj.message || String(errorObj)}\n`;
    }
    process.stderr.write(errStr);
    try {
      fs.appendFileSync(this.logFilePath, errStr, 'utf8');
    } catch (e) {
      console.error('Failed to append error log:', e.message);
    }
  }
}

module.exports = Logger;