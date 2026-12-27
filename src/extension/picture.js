// Tells which YouTube tab a picture-in-picture window belongs to
const tell = on => chrome.runtime.sendMessage({ type: 'pip', on }).catch(() => {});
document.addEventListener('enterpictureinpicture', () => tell(true), true);
document.addEventListener('leavepictureinpicture', () => tell(false), true);
