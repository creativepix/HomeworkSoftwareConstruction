// максимальный размер файла - 20 МБ
const MAX_FILE_SIZE = 20 * 1024 * 1024;

const submissionForm = document.querySelector('#submission-form');
const reportsForm = document.querySelector('#reports-form');
const fileInput = document.querySelector('#submission-file');
const fileLabel = document.querySelector('#file-label');
const submitButton = document.querySelector('#submit-button');
const statusBox = document.querySelector('#submission-status');
const resultCard = document.querySelector('#result-card');

// показываем имя выбранного файла
fileInput.addEventListener('change', function () {
  const file = fileInput.files[0];
  if (file) {
    fileLabel.textContent = file.name + ' (' + Math.round(file.size / 1024) + ' КБ)';
  } else {
    fileLabel.textContent = 'Файл не выбран';
  }
});

// отправка работы
submissionForm.addEventListener('submit', async function (event) {
  event.preventDefault();
  resultCard.hidden = true;
  statusBox.hidden = true;

  const studentName = submissionForm.elements.studentName.value.trim();
  const assignmentId = submissionForm.elements.assignmentId.value.trim();
  const file = fileInput.files[0];

  if (!studentName) {
    showError('Проверьте имя студента, оно не должно быть пустым');
    return;
  }
  if (!assignmentId) {
    showError('Проверьте номер задания, оно не должно быть пустым');
    return;
  }
  if (!file) {
    showError('Выберите файл');
    return;
  }
  if (file.size > MAX_FILE_SIZE) {
    showError('Файл больше 20 МБ');
    return;
  }

  const formData = new FormData();
  formData.append('studentName', studentName);
  formData.append('assignmentId', assignmentId);
  formData.append('file', file);

  submitButton.disabled = true;
  statusBox.hidden = false;
  statusBox.className = '';
  statusBox.textContent = 'Проверяем...';

  try {
    const response = await fetch('/api/submissions', {
      method: 'POST',
      body: formData
    });

    let data = {};
    try {
      data = await response.json();
    } catch (e) {
      // пустой или не json ответ
    }

    if (!response.ok) {
      showError(data.error || 'Ошибка сервера: ' + response.status);
    } else {
      showResult(data);
    }
  } catch (e) {
    showError('Не удалось отправить работу');
  }

  submitButton.disabled = false;
});

// переход к отчётам преподавателя
reportsForm.addEventListener('submit', function (event) {
  event.preventDefault();
  const assignmentId = reportsForm.elements.assignmentId.value.trim();
  if (assignmentId) {
    window.location.href = '/api/assignments/' + encodeURIComponent(assignmentId) + '/dashboard';
  }
});

function showResult(data) {
  const report = data.report;
  statusBox.hidden = true;
  resultCard.hidden = false;
  resultCard.className = report.success ? 'success' : 'failure';
  document.querySelector('#result-status').textContent = report.success ? 'Работа принята' : 'Нужна проверка';
  document.querySelector('#result-details').textContent = report.details;
  document.querySelector('#artifact-id').textContent = data.artifactId;
  document.querySelector('#report-id').textContent = report.id;
  document.querySelector('#download-link').href = '/api/artifacts/' + encodeURIComponent(data.artifactId) + '/content';
}

function showError(message) {
  statusBox.hidden = false;
  statusBox.className = 'error';
  statusBox.textContent = message;
}
