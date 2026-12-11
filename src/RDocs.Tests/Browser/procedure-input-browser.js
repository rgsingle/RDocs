// Exercises generated controls, including the renderer's null metadata and duplicate names.
window.addEventListener('load', async () => {
  const controls = Array.from(document.querySelectorAll('[data-rdocs-control]'));
  const [checkbox, number, serial, file, failOnlyString, failOnlyFile, arithmetic, shortCircuit] = controls;
  const [next, edgeNext] = document.querySelectorAll('[data-rdocs-next]');
  const wrapper = control => control.closest('[data-rdocs-input]');
  const status = (control, expected) => wrapper(control).dataset.rdocsState === expected;
  const message = control => wrapper(control).querySelector('[data-rdocs-status]').textContent;
  const dispatch = control => control.dispatchEvent(new Event('input', { bubbles: true }));
  const selectFile = (control, content, name = 'inspection.txt') => {
    const transfer = new DataTransfer();
    transfer.items.add(new File([content], name, { type: 'text/plain' }));
    control.files = transfer.files;
    control.dispatchEvent(new Event('change', { bubbles: true }));
  };
  const waitFor = async (predicate, failure) => {
    const deadline = performance.now() + 4000;
    while (performance.now() < deadline) {
      if (predicate()) return;
      await new Promise(resolve => setTimeout(resolve, 20));
    }
    throw new Error(failure);
  };
  try {
    if (!next.disabled || !edgeNext.disabled) throw new Error('Unfilled required controls allowed Next.');
    checkbox.checked = true;
    number.value = '12.5';
    serial.value = 'SN-42';
    [checkbox, number, serial].forEach(dispatch);
    selectFile(file, 'RESULT: PASS');
    await waitFor(() => [checkbox, number, serial, file].every(control => status(control, 'passed')) && !next.disabled,
      'All passing values did not enable Next.');
    if (!number.validity.valid) throw new Error('The native number control rejected an allowed fractional value.');
    if (edgeNext.disabled !== true) throw new Error('Another procedure inherited a passing state.');
    if (!next.getAttribute('aria-describedby')?.includes(wrapper(serial).querySelector('output').id))
      throw new Error('Next is not associated with validation statuses.');

    serial.value = 'SN-0';
    dispatch(serial);
    await waitFor(() => status(serial, 'failed') && next.disabled, 'Fail precedence did not block Next.');
    serial.value = 'unmatched';
    dispatch(serial);
    await waitFor(() => status(serial, 'neutral') && next.disabled, 'An unmatched pass rule did not remain neutral.');
    serial.value = 'SN-42';
    dispatch(serial);
    await waitFor(() => status(serial, 'passed') && !next.disabled, 'Corrected string did not restore Next.');

    failOnlyString.value = 'OK';
    dispatch(failOnlyString);
    selectFile(failOnlyFile, '');
    await waitFor(() => status(failOnlyString, 'passed') && status(failOnlyFile, 'passed') && !edgeNext.disabled,
      'Generated fail-only rules did not pass non-matching string and empty-file values.');
    if (failOnlyString.id === failOnlyFile.id) throw new Error('Duplicate names reused a control ID.');
    failOnlyString.value = 'FAIL';
    dispatch(failOnlyString);
    await waitFor(() => status(failOnlyString, 'failed') && edgeNext.disabled, 'Fail-only matching string passed.');
    failOnlyString.value = 'OK';
    dispatch(failOnlyString);
    selectFile(failOnlyFile, 'FAIL');
    await waitFor(() => status(failOnlyFile, 'failed') && edgeNext.disabled, 'Fail-only matching file passed.');
    selectFile(failOnlyFile, 'OK');
    await waitFor(() => status(failOnlyFile, 'passed') && !edgeNext.disabled, 'Duplicate names did not validate independently.');

    arithmetic.value = '1e308';
    dispatch(arithmetic);
    if (!status(arithmetic, 'error') || !edgeNext.disabled) throw new Error('Arithmetic overflow was not an error.');
    arithmetic.value = '0';
    dispatch(arithmetic);
    if (!status(arithmetic, 'error') || !message(arithmetic).includes('Division by zero'))
      throw new Error('Division by zero was not an explicit error.');
    arithmetic.value = '';
    dispatch(arithmetic);
    shortCircuit.value = '0';
    dispatch(shortCircuit);
    if (!status(shortCircuit, 'passed') || edgeNext.disabled) throw new Error('Numeric short circuit did not skip division by zero.');
    arithmetic.focus();
    document.execCommand('insertText', false, '-');
    if (!arithmetic.validity.badInput) throw new Error('Browser did not produce an incomplete numeric value.');
    dispatch(arithmetic);
    if (!status(arithmetic, 'error') || !edgeNext.disabled) throw new Error('An invalid optional number was treated as empty.');
    arithmetic.value = '';
    dispatch(arithmetic);
    if (edgeNext.disabled) throw new Error('Clearing an optional input did not restore Next.');

    selectFile(file, 'RESULT: PASS' + ' '.repeat(1048576 - 12));
    await waitFor(() => status(file, 'passed') && !next.disabled, 'A file exactly at the size limit did not pass.');
    selectFile(file, '\uFEFFRESULT: PASS\r\n');
    await waitFor(() => status(file, 'passed'), 'UTF-8 BOM was not accepted.');
    selectFile(file, Uint8Array.of(0xff));
    await waitFor(() => status(file, 'error') && next.disabled && message(file).includes('UTF-8'),
      'Malformed UTF-8 was not rejected.');
    selectFile(file, new Uint8Array(1048577));
    if (!status(file, 'error') || !message(file).includes('1 MiB')) throw new Error('An oversized file was not rejected.');
    selectFile(file, 'RESULT: FAIL');
    selectFile(file, 'RESULT: PASS');
    await waitFor(() => status(file, 'passed') && !next.disabled, 'A stale file read replaced the latest result.');
    next.click();
    if (document.activeElement !== document.getElementById(next.dataset.rdocsNext))
      throw new Error('Next did not move focus to its immediate target.');

    const config = wrapper(serial).__rdocsConfig;
    config.pass = '[';
    dispatch(serial);
    await waitFor(() => status(serial, 'error') && next.disabled, 'Invalid regex did not block Next.');
    if (!message(serial).includes('evaluated line')) throw new Error('Runtime errors lack an evaluated source location.');
    config.pass = '^(a+)+$';
    config.fail = '!$';
    serial.value = 'a'.repeat(30000) + '!';
    dispatch(serial);
    await waitFor(() => status(serial, 'failed'), 'A matching fail rule did not skip the pathological pass match.');
    config.fail = '^SN-0+$';
    dispatch(serial);
    await waitFor(() => status(serial, 'error') && next.disabled && message(serial).includes('250 ms'),
      'A pathological pattern did not time out safely.');
    document.body.dataset.status = 'passed';
  } catch (error) {
    document.body.dataset.status = 'failed';
    document.body.dataset.error = error.message || String(error);
  }
});
