// AntigravityZhcn DOM Localization Runtime (Production Edition)
// Injected into Electron Preload
(function () {
  const DICT = __ZHCN_DICT_PLACEHOLDER__;
  let exactMap = new Map(Object.entries(DICT.exact || {}));
  let placeholdersMap = new Map(Object.entries(DICT.placeholders || {}));
  let attrMap = new Map(Object.entries(DICT.attributes || {}));
  let patterns = (DICT.patterns || []).map(p => ({
    regex: new RegExp(p.match, 'g'),
    replace: p.replace
  }));

  const IGNORED_TEXT_TAGS = new Set([
    'SCRIPT', 'STYLE', 'CODE', 'PRE', 'TEXTAREA'
  ]);

  function isIgnoredTextContainer(el) {
    if (!el || el.nodeType !== Node.ELEMENT_NODE) return false;
    if (IGNORED_TEXT_TAGS.has(el.tagName)) return true;
    if (el.isContentEditable) return true;
    if (el.classList && (
      el.classList.contains('monaco-editor') ||
      el.classList.contains('monaco-mouse-cursor-text') ||
      el.classList.contains('view-lines') ||
      el.classList.contains('code-snippet')
    )) {
      return true;
    }
    return false;
  }

  function translateText(text) {
    if (!text || typeof text !== 'string') return text;
    const trimmed = text.trim();
    if (!trimmed) return text;

    // 1. Exact match
    if (exactMap.has(trimmed)) {
      const translated = exactMap.get(trimmed);
      return text.replace(trimmed, translated);
    }

    // 2. Pattern match
    for (const pat of patterns) {
      if (pat.regex.test(text)) {
        pat.regex.lastIndex = 0;
        return text.replace(pat.regex, pat.replace);
      }
    }

    // 3. Fallback: Prefix / sub-string match for common compound phrases
    if (/^Learn more about\s+/i.test(trimmed)) {
      const target = trimmed.replace(/^Learn more about\s+/i, '').trim();
      const trTarget = exactMap.get(target) || target;
      return text.replace(trimmed, '了解关于 ' + trTarget + ' 的详情');
    }
    if (trimmed.startsWith('See all (')) {
      return text.replace(trimmed, trimmed.replace('See all (', '查看全部 ('));
    }
    if (trimmed.startsWith('Manage ') && trimmed.endsWith(' folders, agent settings, and permissions.')) {
      const mid = trimmed.substring(7, trimmed.length - 42).trim();
      const trMid = exactMap.get(mid) || (mid === 'project' ? '项目' : mid === 'workspace' ? '工作区' : mid);
      return text.replace(trimmed, '管理' + trMid + '文件夹、智能体设置及权限。');
    }
    if (trimmed.startsWith('Agent settings and permissions for conversations outside of ')) {
      const mid = trimmed.substring(59).replace(/\.$/, '').trim();
      const trMid = exactMap.get(mid) || (mid === 'projects' ? '项目' : mid === 'workspaces' ? '工作区' : mid);
      return text.replace(trimmed, '适用于非' + trMid + '会话的智能体设置与权限策略。');
    }

    return text;
  }

  function translateNode(node) {
    if (!node) return;

    if (node.nodeType === Node.TEXT_NODE) {
      const parent = node.parentElement;
      if (parent && isIgnoredTextContainer(parent)) return;

      const original = node.nodeValue;
      const translated = translateText(original);
      if (translated !== original) {
        node.nodeValue = translated;
      }
      return;
    }

    if (node.nodeType === Node.ELEMENT_NODE) {
      const tag = node.tagName;
      if (tag === 'SCRIPT' || tag === 'STYLE' || tag === 'SVG' || tag === 'PATH') return;

      // Handle placeholder
      if (node.placeholder) {
        const pl = node.placeholder.trim();
        if (placeholdersMap.has(pl)) {
          node.placeholder = placeholdersMap.get(pl);
        } else {
          const tr = translateText(pl);
          if (tr !== pl) node.placeholder = tr;
        }
      }

      // Handle title
      if (node.title) {
        const tr = node.title.trim();
        if (attrMap.has(tr)) {
          node.title = attrMap.get(tr);
        } else {
          const trans = translateText(tr);
          if (trans !== tr) node.title = trans;
        }
      }

      // Handle aria-label
      const aria = node.getAttribute('aria-label');
      if (aria) {
        const ar = aria.trim();
        if (attrMap.has(ar)) {
          node.setAttribute('aria-label', attrMap.get(ar));
        } else {
          const trans = translateText(ar);
          if (trans !== ar) node.setAttribute('aria-label', trans);
        }
      }

      // Handle data-tooltip
      const dt = node.getAttribute('data-tooltip');
      if (dt) {
        const dtTrim = dt.trim();
        if (attrMap.has(dtTrim)) {
          node.setAttribute('data-tooltip', attrMap.get(dtTrim));
        } else {
          const trans = translateText(dtTrim);
          if (trans !== dtTrim) node.setAttribute('data-tooltip', trans);
        }
      }

      // If this element itself is a text-ignored container, protect its child text nodes
      if (isIgnoredTextContainer(node)) {
        const actionButtons = node.querySelectorAll('button[aria-label], [title], [data-tooltip]');
        actionButtons.forEach(btn => translateNode(btn));
        return;
      }

      // Walk child nodes
      for (let child = node.firstChild; child; child = child.nextSibling) {
        translateNode(child);
      }
    }
  }

  let scheduled = false;
  const pendingNodes = new Set();

  function processPending() {
    scheduled = false;
    for (const node of pendingNodes) {
      if (document.contains(node)) {
        translateNode(node);
      }
    }
    pendingNodes.clear();
  }

  function queueNode(node) {
    pendingNodes.add(node);
    if (!scheduled) {
      scheduled = true;
      if (typeof queueMicrotask === 'function') {
        queueMicrotask(processPending);
      } else {
        setTimeout(processPending, 0);
      }
    }
  }

  const observer = new MutationObserver((mutations) => {
    for (const mut of mutations) {
      if (mut.type === 'childList') {
        for (let i = 0; i < mut.addedNodes.length; i++) {
          queueNode(mut.addedNodes[i]);
        }
      } else if (mut.type === 'characterData') {
        queueNode(mut.target);
      } else if (mut.type === 'attributes') {
        queueNode(mut.target);
      }
    }
  });

  function init() {
    translateNode(document.body);
    observer.observe(document.body, {
      childList: true,
      subtree: true,
      characterData: true,
      attributes: true,
      attributeFilter: ['title', 'aria-label', 'placeholder', 'data-tooltip']
    });
  }

  window.__antigravity_zhcn_reapply = function (newDict) {
    if (newDict) {
      exactMap = new Map(Object.entries(newDict.exact || {}));
      placeholdersMap = new Map(Object.entries(newDict.placeholders || {}));
      attrMap = new Map(Object.entries(newDict.attributes || {}));
      patterns = (newDict.patterns || []).map(p => ({
        regex: new RegExp(p.match, 'g'),
        replace: p.replace
      }));
    }
    translateNode(document.body);
  };

  if (window.__antigravity_zhcn_observer) {
    try { window.__antigravity_zhcn_observer.disconnect(); } catch (e) {}
  }
  if (window.__antigravity_zhcn_interval) {
    try { clearInterval(window.__antigravity_zhcn_interval); } catch (e) {}
  }

  window.__antigravity_zhcn_installed = true;
  window.__antigravity_zhcn_observer = observer;

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init, { once: true });
  } else {
    init();
  }

  // Periodic safety pass for dynamic modals/popovers rendered outside normal flow
  window.__antigravity_zhcn_interval = setInterval(() => {
    const dialogs = document.querySelectorAll('[role="dialog"], [role="menu"], [role="listbox"], [role="tooltip"], [data-radix-popper-content-wrapper], [data-state="open"], div[class*="modal"], div[class*="popover"]');
    dialogs.forEach(d => translateNode(d));
  }, 250);
})();