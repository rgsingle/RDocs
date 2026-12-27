// RDocs global behavior: enable procedure buttons only when their next target is valid.
(() => {
  const procedureSelector = '[data-rdocs-procedure], [data-rdoc-procedure]';
  const stepSelector = '[data-rdocs-step], [data-rdoc-step]';
  const inputSelector = '[data-rdocs-input]';
  const maxFileBytes = 1048576;
  const maxRegexJobs = 4;
  const maxRegexQueue = 32;
  const regexQueue = [];
  let activeRegexJobs = 0;
  // Keep worker code fixed: author patterns travel only through structured message data.
  const regexWorkerSource = `
    self.onmessage = event => {
      try {
        const data = event.data;
        const pass = data.pass === null ? null : new RegExp(data.pass, data.flags);
        const fail = data.fail === null ? null : new RegExp(data.fail, data.flags);
        const failed = fail ? fail.test(data.text) : false;
        self.postMessage({ failed, passed: !failed && pass ? pass.test(data.text) : null });
      } catch (error) {
        self.postMessage({ error: String(error && error.message || 'Invalid regular expression') });
      }
    };
  `;

  // Interpret only the bounded, data-only expression tree produced by the Markdown parser.
  function evaluateNumericRule(root, value) {
    let operations = 0;
    // Reject overflow before a comparison can turn it into a passing boolean.
    function finite(result) {
      if (!Number.isFinite(result)) throw new Error('Numeric validation produced a non-finite result.');
      return result;
    }
    function evaluate(node, depth) {
      if (!node || depth > 32 || ++operations > 128) throw new Error('Invalid numeric validation rule.');
      if (node.kind === 'number') return node.value;
      if (node.kind === 'value') return value;
      if (node.kind === 'boolean') return node.operator === 'true';
      if (node.kind === 'unary' || node.kind === 'not') {
        const operand = evaluate(node.left, depth + 1);
        if (node.operator === '!') return !operand;
        if (node.operator === '+') return +operand;
        if (node.operator === '-') return -operand;
        throw new Error('Unsupported numeric validation operator.');
      }
      if (node.kind !== 'binary') throw new Error('Invalid numeric validation rule.');
      const left = evaluate(node.left, depth + 1);
      if (node.operator === '&&') return left && evaluate(node.right, depth + 1);
      if (node.operator === '||') return left || evaluate(node.right, depth + 1);
      const right = evaluate(node.right, depth + 1);
      switch (node.operator) {
        case '+': return finite(left + right);
        case '-': return finite(left - right);
        case '*': return finite(left * right);
        case '/':
          if (right === 0) throw new Error('Division by zero in numeric validation.');
          return finite(left / right);
        case '%':
          if (right === 0) throw new Error('Division by zero in numeric validation.');
          return finite(left % right);
        case '==': return left === right;
        case '!=': return left !== right;
        case '<': return left < right;
        case '<=': return left <= right;
        case '>': return left > right;
        case '>=': return left >= right;
        default: throw new Error('Unsupported numeric validation operator.');
      }
    }
    const result = evaluate(root, 0);
    if (typeof result !== 'boolean') throw new Error('Numeric validation did not produce true or false.');
    return result;
  }

  // Runs regular expressions in disposable workers so pathological patterns cannot freeze the page.
  function runRegex(text, config) {
    let settled = false;
    let worker = null;
    let timer = null;
    let rejectJob;
    let resolveJob;
    const job = {
      promise: new Promise((resolve, reject) => { resolveJob = resolve; rejectJob = reject; }),
      cancel() {
        finish(new Error('Validation cancelled.'));
      }
    };
    function finish(error, result) {
      if (settled) return;
      settled = true;
      job.settled = true;
      if (timer !== null) window.clearTimeout(timer);
      if (worker) { worker.terminate(); worker = null; }
      if (job.active) { activeRegexJobs--; job.active = false; }
      if (error) rejectJob(error);
      else resolveJob(result);
      pumpRegexQueue();
    }
    job.start = () => {
      if (settled) return;
      try {
        const url = URL.createObjectURL(new Blob([regexWorkerSource], { type: 'text/javascript' }));
        try { worker = new Worker(url); }
        finally { URL.revokeObjectURL(url); }
      } catch (_) {
        finish(new Error('Regular-expression validation is unavailable in this browser or blocked by Content Security Policy.'));
        return;
      }
      worker.onmessage = event => {
        if (event.data && event.data.error) finish(new Error(event.data.error));
        else finish(null, event.data);
      };
      worker.onerror = () => finish(new Error('Regular-expression worker failed to start or was blocked by Content Security Policy.'));
      timer = window.setTimeout(() => finish(new Error('Regular-expression validation exceeded the 250 ms time limit.')), 250);
      worker.postMessage({ text, pass: config.pass === undefined ? null : config.pass, fail: config.fail === undefined ? null : config.fail, flags: config.flags || '' });
    };
    if (activeRegexJobs + regexQueue.length >= maxRegexQueue) {
      finish(new Error('Too many input validations are pending.'));
    } else {
      regexQueue.push(job);
      pumpRegexQueue();
    }
    return job;
  }

  // Starts queued regular-expression jobs within a fixed concurrency bound.
  function pumpRegexQueue() {
    while (activeRegexJobs < maxRegexJobs && regexQueue.length) {
      const job = regexQueue.shift();
      if (job.settled) continue;
      activeRegexJobs++;
      job.active = true;
      job.start();
    }
  }

  // Updates the text-only status output and its non-color state hook.
  function setInputState(wrapper, state, message) {
    const status = wrapper.querySelector('[data-rdocs-status]');
    if (!status) return;
    wrapper.dataset.rdocsState = state;
    status.dataset.state = state;
    const config = wrapper.__rdocsConfig;
    if (state === 'error' && config && Number.isInteger(config.sourceLine))
      message += ` (evaluated line ${config.sourceLine}, column ${config.sourceColumn})`;
    status.textContent = message;
  }

  // Determines whether the current value is empty for optional-input gating.
  function isInputEmpty(config, control) {
    if (config.type === 'checkbox') return !control.checked;
    if (config.type === 'file') return !control.files || control.files.length === 0;
    if (config.type === 'number' && control.validity.badInput) return false;
    return control.value === '';
  }

  // Reports whether every required or filled optional input in this step has passed.
  function canAdvance(step) {
    return Array.from(step.querySelectorAll(inputSelector)).every(wrapper => {
      const config = wrapper.__rdocsConfig;
      const control = wrapper.querySelector('[data-rdocs-control]');
      if (!config || !control) return false;
      if (!config.required && isInputEmpty(config, control)) return true;
      return wrapper.dataset.rdocsState === 'passed';
    });
  }

  // Synchronizes Next button state with all input outcomes in its own step.
  function updateNextButtons(step) {
    const procedure = step.closest(procedureSelector);
    if (!procedure) return;
    const statuses = Array.from(step.querySelectorAll('[data-rdocs-status][id]')).map(status => status.id).join(' ');
    Array.from(procedure.querySelectorAll('button[data-rdocs-next], button[data-rdoc-next]'))
      .filter(button => button.closest(stepSelector) === step)
      .forEach(button => {
        button.disabled = !canAdvance(step);
        if (statuses) button.setAttribute('aria-describedby', statuses);
      });
  }

  // Validates one control and ignores any asynchronous result superseded by a newer value.
  function validateInput(wrapper) {
    const control = wrapper.querySelector('[data-rdocs-control]');
    const config = wrapper.__rdocsConfig;
    if (!control || !config) return;
    wrapper.__rdocsGeneration = (wrapper.__rdocsGeneration || 0) + 1;
    const generation = wrapper.__rdocsGeneration;
    if (wrapper.__rdocsJob) {
      wrapper.__rdocsJob.cancel();
      wrapper.__rdocsJob = null;
    }
    const step = wrapper.closest(stepSelector);
    const finish = (state, message) => {
      if (generation !== wrapper.__rdocsGeneration) return;
      setInputState(wrapper, state, message);
      if (step) updateNextButtons(step);
    };

    if (config.type === 'checkbox') {
      if (control.checked) finish('passed', 'Passed: checked.');
      else if (config.required) finish('neutral', 'Required: check this box to continue.');
      else finish('neutral', 'Optional: not selected.');
      return;
    }

    if (isInputEmpty(config, control)) {
      finish('neutral', config.required ? 'Required: enter or select a value.' : 'Optional: no value supplied.');
      return;
    }

    if (config.type === 'number') {
      const value = control.valueAsNumber;
      if (!Number.isFinite(value)) {
        finish('error', 'Enter a finite number.');
        return;
      }
      try {
        const passed = evaluateNumericRule(config.numericRule, value);
        finish(passed ? 'passed' : 'failed', passed ? 'Passed: numeric condition is true.' : 'Failed: numeric condition is false.');
      } catch (error) {
        finish('error', error && error.message ? error.message : 'Numeric validation failed.');
      }
      return;
    }

    const runPatterns = text => {
      if (generation !== wrapper.__rdocsGeneration) return;
      finish('pending', 'Checking pattern...');
      const job = runRegex(text, config);
      wrapper.__rdocsJob = job;
      job.promise.then(result => {
        if (generation !== wrapper.__rdocsGeneration) return;
        wrapper.__rdocsJob = null;
        if (result.failed) finish('failed', 'Failed: the fail pattern matched.');
        else if (result.passed === true) finish('passed', 'Passed: the pass pattern matched.');
        else if (config.pass == null) finish('passed', 'Passed: the fail pattern did not match.');
        else finish('neutral', 'No pattern matched; a pass pattern is still required.');
      }).catch(error => {
        if (generation !== wrapper.__rdocsGeneration) return;
        wrapper.__rdocsJob = null;
        finish('error', error && error.message ? error.message : 'Pattern validation failed.');
      });
    };

    if (config.type === 'string') {
      if (control.value.length > 65536) {
        finish('error', 'Text exceeds the 65,536-character limit.');
        return;
      }
      runPatterns(control.value);
      return;
    }

    if (config.type === 'file') {
      const file = control.files && control.files[0];
      if (!file) {
        finish('neutral', config.required ? 'Required: select a text file.' : 'Optional: no file selected.');
        return;
      }
      if (file.size > maxFileBytes) {
        finish('error', 'File exceeds the 1 MiB limit.');
        return;
      }
      finish('pending', 'Reading local text file...');
      file.arrayBuffer().then(buffer => {
        if (generation !== wrapper.__rdocsGeneration) return;
        let text;
        try {
          text = new TextDecoder('utf-8', { fatal: true, ignoreBOM: true }).decode(buffer);
          if (text.charCodeAt(0) === 0xFEFF) text = text.slice(1);
        } catch (_) {
          finish('error', 'File is not valid UTF-8 text.');
          return;
        }
        runPatterns(text);
      }).catch(() => finish('error', 'Could not read the selected local file.'));
    }
  }

  // Initializes controls only when their data contract can be read safely.
  function initializeInputs() {
    document.querySelectorAll(inputSelector).forEach(wrapper => {
      if (wrapper.dataset.rdocsInputInitialized) return;
      wrapper.dataset.rdocsInputInitialized = 'true';
      const control = wrapper.querySelector('[data-rdocs-control]');
      try {
        const config = JSON.parse(wrapper.getAttribute('data-rdocs-config') || '');
        if (!control || !config || typeof config.required !== 'boolean' ||
            !['checkbox', 'number', 'string', 'file'].includes(config.type)) {
          throw new Error('Invalid input metadata.');
        }
        wrapper.__rdocsConfig = config;
        control.addEventListener(config.type === 'file' ? 'change' : 'input', () => validateInput(wrapper));
        validateInput(wrapper);
      } catch (_) {
        if (control) control.disabled = true;
        setInputState(wrapper, 'error', 'Input validation is unavailable because its metadata is invalid.');
        const step = wrapper.closest(stepSelector);
        if (step) updateNextButtons(step);
      }
    });
  }

  // Resolve only the immediate next step within the current procedure.
  function targetFor(button) {
    const current = button.closest(stepSelector);
    const procedure = button.closest(procedureSelector);
    if (!current || !procedure || current.closest(procedureSelector) !== procedure) return null;
    const steps = Array.from(procedure.querySelectorAll(stepSelector))
      .filter(step => step.closest(procedureSelector) === procedure);
    const index = steps.indexOf(current);
    const next = index >= 0 ? steps[index + 1] : null;
    const modern = button.getAttribute('data-rdocs-next');
    const legacy = button.getAttribute('data-rdoc-next');
    if (modern !== null && legacy !== null && modern !== legacy) return null;
    const id = modern || legacy;
    if (!next || !id || next.id !== id) return null;
    const matches = Array.from(document.querySelectorAll('[id]')).filter(element => element.id === id);
    return matches.length === 1 && matches[0] === next ? next : null;
  }

  // Reveal controls only after their targets have been validated.
  function initialize() {
    document.querySelectorAll('button[data-rdocs-next], button[data-rdoc-next]').forEach(button => {
      if (!targetFor(button)) return;
      button.hidden = false;
      const step = button.closest(stepSelector);
      if (step) button.disabled = step.querySelector(inputSelector) ? !canAdvance(step) : false;
      if (button.dataset.rdocsInitialized || button.dataset.rdocInitialized) return;
      button.dataset.rdocsInitialized = 'true';
      button.dataset.rdocInitialized = 'true';
      button.addEventListener('click', () => {
        const target = targetFor(button);
        if (!target || step && !canAdvance(step)) {
          button.hidden = true;
          if (step) button.disabled = true;
          return;
        }
        target.focus({ preventScroll: true });
        const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        target.scrollIntoView({ behavior: reduced ? 'instant' : 'smooth', block: 'start' });
      });
    });
  }

  // Enhance complete menu disclosures only; untouched lists remain usable without scripting.
  function initializeNavigation() {
    const ids = new Map();
    document.querySelectorAll('[id]').forEach(element => {
      ids.set(element.id, ids.has(element.id) ? null : element);
    });
    document.querySelectorAll('.rdoc-site-nav').forEach(nav => {
      if (nav.dataset.rdocsNavigationInitialized) return;
      const buttons = Array.from(nav.querySelectorAll('button.rdoc-nav-toggle'));
      const pairs = buttons.map(button => {
        const list = ids.get(button.getAttribute('aria-controls'));
        return list && list.tagName === 'UL' && list.parentElement === button.parentElement ? [button, list] : null;
      });
      if (pairs.some(pair => !pair)) return;
      nav.dataset.rdocsNavigationInitialized = 'true';
      const close = (button, list) => {
        list.hidden = true;
        button.setAttribute('aria-expanded', 'false');
        pairs.forEach(([childButton, childList]) => {
          if (list.contains(childButton)) {
            childList.hidden = true;
            childButton.setAttribute('aria-expanded', 'false');
          }
        });
      };
      pairs.forEach(([button, list]) => {
        close(button, list);
        button.hidden = false;
        button.addEventListener('click', () => {
          if (!list.hidden) { close(button, list); return; }
          pairs.forEach(([other, otherList]) => {
            if (other !== button && other.parentElement.parentElement === button.parentElement.parentElement)
              close(other, otherList);
          });
          list.hidden = false;
          button.setAttribute('aria-expanded', 'true');
          list.classList.remove('rdoc-nav-flip');
          if (list.getBoundingClientRect().right > document.documentElement.clientWidth)
            list.classList.add('rdoc-nav-flip');
        });
      });
      nav.addEventListener('keydown', event => {
        if (event.key !== 'Escape') return;
        const open = pairs.filter(([button, list]) => !list.hidden && button.parentElement.contains(event.target));
        if (!open.length) return;
        const [button, list] = open[open.length - 1];
        close(button, list);
        button.focus();
        event.preventDefault();
      });
      document.addEventListener('click', event => {
        if (!nav.contains(event.target)) pairs.forEach(([button, list]) => close(button, list));
      });
      nav.classList.add('rdoc-nav-enhanced');
    });
  }

  // Add copy-to-clipboard functionality for code blocks.
  function initializeCopyButtons() {
    document.querySelectorAll('.rdoc-copy-button').forEach(button => {
      if (button.dataset.rdocsCopyInitialized) return;
      button.dataset.rdocsCopyInitialized = 'true';
      const container = button.closest('.rdoc-code-container');
      if (!container) return;
      const code = container.querySelector('code');
      if (!code) return;
      button.addEventListener('click', async () => {
        const text = code.textContent || '';
        const originalLabel = button.querySelector('.rdoc-copy-button-label');
        const originalText = originalLabel ? originalLabel.textContent : 'Copy';
        try {
          await navigator.clipboard.writeText(text);
          if (originalLabel) originalLabel.textContent = 'Copied!';
          setTimeout(() => {
            if (originalLabel) originalLabel.textContent = originalText;
          }, 1500);
        } catch (_) {
          if (originalLabel) originalLabel.textContent = 'Failed';
          setTimeout(() => {
            if (originalLabel) originalLabel.textContent = originalText;
          }, 1500);
        }
      });
    });
  }

  // Initialize the independent enhancements after the document is ready.
  function initializeAll() { initializeCopyButtons(); initializeInputs(); initialize(); initializeNavigation(); }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initializeAll);
  else initializeAll();
})();
