(() => {
  const notificationButton = document.querySelector("[data-notification-sound]");
  if (notificationButton) {
    const AudioContext = window.AudioContext || window.webkitAudioContext;
    const status = document.getElementById("notification-sound-status");
    const notificationOverlay = document.getElementById("queueNotificationOverlay");
    let audioContext;

    const closeNotification = () => {
      if (notificationOverlay) {
        notificationOverlay.hidden = true;
      }
    };

    notificationOverlay?.addEventListener("click", (event) => {
      if (event.target === notificationOverlay) {
        closeNotification();
      }
    });
    notificationOverlay?.querySelector("[data-close-queue-notification]")
      ?.addEventListener("click", closeNotification);

    notificationButton.addEventListener("click", async () => {
      if (!AudioContext) {
        if (status) status.textContent = "Trình duy?t không h? tr? phát âm thanh.";
        return;
      }

      audioContext ??= new AudioContext();
      await audioContext.resume();

      const startTime = audioContext.currentTime;
      [880, 1108, 1318].forEach((frequency, index) => {
        const oscillator = audioContext.createOscillator();
        const gain = audioContext.createGain();
        const toneStart = startTime + index * 0.32;
        const toneEnd = toneStart + 0.9;

        oscillator.type = "sine";
        oscillator.frequency.setValueAtTime(frequency, toneStart);
        gain.gain.setValueAtTime(0, toneStart);
        gain.gain.linearRampToValueAtTime(0.45, toneStart + 0.01);
        gain.gain.exponentialRampToValueAtTime(0.001, toneEnd);
        oscillator.connect(gain).connect(audioContext.destination);
        oscillator.start(toneStart);
        oscillator.stop(toneEnd);
      });

      if (notificationOverlay) {
        notificationOverlay.hidden = false;
      }
      if (status) status.textContent = "?ã phát th? ti?ng thông báo.";
    });
  }

  const announcement = document.querySelector(".v2-announcement[data-voice-enabled='true'][data-message]");
  if (!announcement || !("speechSynthesis" in window) || !("SpeechSynthesisUtterance" in window)) {
    return;
  }

  const message = announcement.dataset.message;
  const ticket = document.querySelector(".v2-queue-number")?.textContent?.trim() ?? "queue";
  const key = `queue-announcement:${ticket}`;
  if (sessionStorage.getItem(key) === message) {
    return;
  }

  sessionStorage.setItem(key, message);
  const utterance = new SpeechSynthesisUtterance(message);
  utterance.lang = document.documentElement.lang || "en";
  window.speechSynthesis.speak(utterance);
})();
