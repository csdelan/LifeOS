import { useEffect, useRef, useState } from "react";
import { dictatesWithKeyboard, speechCtor, type SpeechCtor } from "@/lib/speech";

/**
 * Speaks into a text box: what's said is added to what the box held when it started. Only the
 * words are kept, no recording. Not offered where the browser can't, or on a phone, whose keyboard
 * has a mic of its own.
 */
export function useDictation(text: string, onText: (text: string) => void) {
  const [listening, setListening] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const session = useRef<InstanceType<SpeechCtor> | null>(null);
  const available = !!speechCtor() && !dictatesWithKeyboard();

  function stop() {
    session.current?.stop();
  }

  function start() {
    const Ctor = speechCtor();
    if (!Ctor || session.current) return;
    const before = text.trim() ? `${text.trimEnd()} ` : "";
    const rec = new Ctor();
    rec.continuous = true;
    rec.interimResults = true;
    rec.lang = navigator.language || "en-US";
    rec.onresult = (ev) => {
      let said = "";
      for (let i = 0; i < ev.results.length; i++) said += ev.results[i][0]?.transcript ?? "";
      if (session.current === rec) onText(before + said.trimStart());
    };
    rec.onerror = (ev) => {
      if (ev.error === "not-allowed" || ev.error === "service-not-allowed") {
        setError("Microphone access was denied. Allow it in the browser settings, or type it.");
      } else if (ev.error !== "no-speech" && ev.error !== "aborted") {
        setError("Dictation stopped. Try again, or type it.");
      }
    };
    rec.onend = () => {
      if (session.current !== rec) return;
      session.current = null;
      setListening(false);
    };
    session.current = rec;
    setError(null);
    setListening(true);
    try {
      rec.start();
    } catch {
      session.current = null;
      setListening(false);
      setError("Dictation couldn't start. Try again, or type it.");
    }
  }

  /** Ends it and drops anything still on its way, so words can't land in the next entry. */
  function cancel() {
    const rec = session.current;
    session.current = null;
    rec?.abort();
    setListening(false);
    setError(null);
  }

  useEffect(
    () => () => {
      const rec = session.current;
      session.current = null;
      rec?.abort();
    },
    [],
  );

  return { available, listening, error, start, stop, cancel };
}
