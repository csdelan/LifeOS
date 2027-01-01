/** The browser's speech recognition, and whether this device dictates with its keyboard instead (CAP-2). */

export type SpeechCtor = new () => {
  continuous: boolean;
  interimResults: boolean;
  lang: string;
  onresult: ((ev: SpeechResultEvent) => void) | null;
  onerror: ((ev: { error?: string }) => void) | null;
  onend: (() => void) | null;
  start(): void;
  stop(): void;
  abort(): void;
};

type SpeechResultEvent = {
  resultIndex: number;
  results: ArrayLike<{ isFinal: boolean; 0: { transcript: string } }>;
};

export function speechCtor(): SpeechCtor | undefined {
  const w = window as unknown as {
    SpeechRecognition?: SpeechCtor;
    webkitSpeechRecognition?: SpeechCtor;
  };
  return w.SpeechRecognition ?? w.webkitSpeechRecognition;
}

/**
 * Whether this is a phone or tablet, which dictates with its keyboard's mic rather than the page's
 * (Chris, 2026-11-16, CAP-2). Chrome on Android gives the microphone to one listener at a time:
 * while the page recorded the audio, its speech recognition heard nothing, so a reflection
 * dictated on the phone kept a recording and no words, and the nightly sweep files only words.
 * The keyboard's own dictation (Gboard's voice typing) writes into the transcript box instead.
 */
export function dictatesWithKeyboard(): boolean {
  return window.matchMedia?.("(pointer: coarse) and (hover: none)").matches === true;
}
