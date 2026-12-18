// Copy-to-clipboard buttons: <button data-copy="#id">
document.addEventListener('click', function (e) {
  var btn = e.target.closest('[data-copy]');
  if (!btn) return;
  var src = document.querySelector(btn.getAttribute('data-copy'));
  if (!src) return;
  navigator.clipboard.writeText(src.value || src.textContent).then(function () {
    var old = btn.innerHTML;
    btn.textContent = 'Copied';
    setTimeout(function () { btn.innerHTML = old; }, 1600);
  });
});
// Show the chosen file name next to the upload button.
document.addEventListener('change', function (e) {
  var input = e.target;
  if (input.type !== 'file' || !input.files.length) return;
  var box = input.closest('.file');
  var name = box && box.querySelector('strong');
  if (name) name.textContent = input.files[0].name;
});
