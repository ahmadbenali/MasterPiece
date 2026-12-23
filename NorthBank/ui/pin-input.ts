// Views/Customer/_PinInput.cshtml: one real, invisible input lies over 4 boxes, and this file draws its value in them.
// One input keeps paste, Backspace, the number keyboard and screen readers working without extra code.
for (const root of document.querySelectorAll<HTMLElement>('[data-pin]')) {
  const input = root.querySelector<HTMLInputElement>('input')!;
  const boxes = root.querySelectorAll<HTMLElement>('[data-pin-box]');

  const draw = (): void => {
    const focused = document.activeElement === input;
    const active = Math.min(input.value.length, boxes.length - 1);
    boxes.forEach((box, index) => {
      box.toggleAttribute('data-filled', index < input.value.length);
      box.toggleAttribute('data-active', focused && index === active);
    });
  };
  // the boxes show no cursor, so it always stays after the last number
  const cursorToEnd = (): void => input.setSelectionRange(input.value.length, input.value.length);

  input.addEventListener('input', () => {
    const numbers = input.value.replace(/[^0-9]/g, '');
    if (numbers !== input.value) input.value = numbers;
    draw();
  });
  input.addEventListener('focus', () => { cursorToEnd(); draw(); });
  input.addEventListener('click', cursorToEnd);
  input.addEventListener('keydown', event => {
    if (['ArrowLeft', 'ArrowUp', 'Home'].includes(event.key)) event.preventDefault();
  });
  input.addEventListener('blur', draw);
  draw();
}
