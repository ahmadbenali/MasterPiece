const form = document.getElementById("accessForm");
const modeButtons = [...document.querySelectorAll("[data-mode]")];
const title = document.getElementById("formTitle");
let currentMode = "login";
const loginAction = form.action;
// sign-up is one form shown in 3 steps; only the login page has them, not the preview pages
const progress = document.getElementById("signupProgress");
const stepNames = ["Login details", "About you", "More about you (optional)"];
const stepParts = [...form.querySelectorAll("[data-step]")];
let step = 1;
function showStep(next) {
  step = next;
  stepParts.forEach(part => part.hidden = Number(part.dataset.step) !== step);
  document.getElementById("signupStepText").textContent = `Step ${step} of ${stepNames.length}: ${stepNames[step - 1]}`;
  progress.querySelectorAll("i").forEach((bar, index) => bar.classList.toggle("done", index < step));
  document.getElementById("signupBack").hidden = step === 1;
  document.getElementById("submitAccess").textContent = step === stepNames.length ? "Create account " : "Next ";
}
function focusStep() {
  stepParts.find(part => !part.hidden).querySelector("input,select").focus();
}
document.getElementById("signupBack")?.addEventListener("click", () => {
  showStep(step - 1);
  focusStep();
});
function setMode(mode) {
  currentMode = mode;
  const signup = mode === "signup";
  const roleControls = document.querySelector(".role-buttons");
  if (signup) {
    selectedRole = 'personal';
    if (roleSelect) roleSelect.value = selectedRole;
    updateRole();
  }
  if (roleControls) roleControls.hidden = signup;
  roleSelect?.querySelectorAll('option').forEach(option => {
    if (option.value === 'admin') option.disabled = signup;
  });
  roleButtons.forEach(button => {
    const role = {admin:'agent',manager:'manager',personal:'customer'}[button.dataset.accessRole];
    button.textContent = `${signup ? 'Sign up' : 'Log in'} as ${role}`;
  });
  modeButtons.forEach((button) =>
    button.setAttribute("aria-pressed", String(button.dataset.mode === mode)),
  );
    document.getElementById("nameField").hidden = !signup;
    if (form.method === "post") {   // the real form; the preview pages have no method="post"
        form.action = signup ? "/account/register" : loginAction;
        document.getElementById("accountTypeField").hidden = !signup;
        form.elements.name.required = signup;
        form.elements.password.minLength = signup ? 8 : 0;
    }
  document.getElementById("formDescription").textContent = signup
    ? "Enter your details. Our team checks them before your first login."
    : "Enter your registered email and password to proceed.";
  title.textContent = signup ? "Create your account" : title.dataset.loginTitle;
  document.getElementById("submitAccess").textContent = signup
    ? "Create account "
    : "Continue ";
  if (progress) {
    form.noValidate = signup;   // the browser cannot check a hidden step; the submit handler checks each one
    form.querySelectorAll("fieldset").forEach(part => part.hidden = part.disabled = !signup);   // disabled: a login does not send them
    form.querySelector(".form-options").hidden = form.querySelector(".help-links").hidden = signup;   // only for a login
    progress.hidden = !signup;
    document.getElementById("signupBack").hidden = true;
    if (signup) showStep(1);
  }
  document.getElementById("modePrompt").textContent = signup
    ? "Already have an account?"
    : "New to northBank?";
  document.getElementById("alternateMode").textContent = signup
    ? "Log in "
    : "Open a new account →";
  document.getElementById("formMessage").hidden = true;
}
modeButtons.forEach((button) =>
  button.addEventListener("click", () => setMode(button.dataset.mode)),
);
document
  .getElementById("alternateMode")
  .addEventListener("click", () =>
    setMode(currentMode === "login" ? "signup" : "login"),
  );
document.getElementById("forgotPassword").addEventListener("click", () => {
  const message = document.getElementById("formMessage");
  message.textContent =
    "This is a sample sign-in screen. Password recovery is unavailable in this preview.";
  message.hidden = false;
});
const roleSelect = document.getElementById("accountRole");
const roleButtons = [...document.querySelectorAll("[data-access-role]")];
let selectedRole = roleSelect?.value || "personal";
function updateRole() {
  if (!roleSelect && !roleButtons.length) return;
  
  roleButtons.forEach((button) =>
    button.setAttribute(
      "aria-pressed",
      String(button.dataset.accessRole === selectedRole),
    ),
  );
  const badge = document.querySelector(".access-badge");
  if (badge)
    badge.textContent =
      selectedRole === "manager" ? "MANAGER ACCESS" : selectedRole === "admin" ? "AGENT ACCESS" : "CUSTOMER ACCESS";
}
roleSelect?.addEventListener("change", () => {
  selectedRole = roleSelect.value;
  updateRole();
});
roleButtons.forEach((button) =>
  button.addEventListener("click", () => {
    if (currentMode === 'signup' && button.dataset.accessRole !== 'personal') return;
    selectedRole = button.dataset.accessRole;
    if (roleSelect) roleSelect.value = selectedRole;
    updateRole();
  }),
);
const requestedRole = new URLSearchParams(window.location.search).get('role');
if (['personal','admin','manager'].includes(requestedRole)) selectedRole = requestedRole;
updateRole();
form.addEventListener("submit", (event) => {
    if (progress && currentMode === "signup") {
      const wrong = [...form.elements].find(field => field.willValidate && !field.checkValidity()
        && Number(field.closest("[data-step]")?.dataset.step) <= step);
      if (wrong) {
        event.preventDefault();
        showStep(Number(wrong.closest("[data-step]").dataset.step));
        wrong.reportValidity();
      } else if (step < stepNames.length) {
        event.preventDefault();
        showStep(step + 1);
        focusStep();
      }
      return;   // the last step: let the browser send the form
    }
    if (form.method === "post") return;   // real login: let the browser send the form
  event.preventDefault();
  if (currentMode === 'signup' && selectedRole !== 'personal') return;
  const route = roleSelect || roleButtons.length
    ? selectedRole === "manager" ? "/manager" : selectedRole === "admin"
      ? "/admin"
      : "/customer"
    : form.getAttribute("action");
 
  window.location.assign(selectedRole === 'manager' ? '/admin' : route);
});
const startMode = form.dataset.startMode || new URLSearchParams(window.location.search).get("mode");
if (startMode === "signup") {
    setMode("signup");
    const message = document.getElementById("formMessage");
    message.hidden = !message.textContent;   // setMode hides the message; show the server's error again
}

document.getElementById("contactAssistance").addEventListener("click", () => {
  const message = document.getElementById("formMessage");
  message.textContent = "Contact assistance is unavailable in this preview.";
  message.hidden = false;
});


// Decorative floating paths from Hirael Login 03 (Mohammad Shehadeh, MIT).
const pathContainer = document.querySelector('.auth-paths');
if (pathContainer) {
  for (const position of [1, -1]) {
    const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
    svg.setAttribute('viewBox', '0 0 696 316');
    svg.setAttribute('fill', 'none');
    for (let i = 0; i < 36; i++) {
      const path = document.createElementNS(svg.namespaceURI, 'path');
      path.setAttribute('d', `M-${380-i*5*position} -${189+i*6}C-${380-i*5*position} -${189+i*6} -${312-i*5*position} ${216-i*6} ${152-i*5*position} ${343-i*6}C${616-i*5*position} ${470-i*6} ${684-i*5*position} ${875-i*6} ${684-i*5*position} ${875-i*6}`);
      path.setAttribute('stroke', 'currentColor');
      path.setAttribute('stroke-width', .5+i*.03);
      path.setAttribute('stroke-opacity', Math.min(.32, .06+i*.008));
      path.setAttribute('pathLength', '1');
      path.style.setProperty('--flow-time', `${20+(Math.sin(i+1)*10000%1+1)%1*10}s`);
      svg.append(path);
    }
    pathContainer.append(svg);
  }
}
