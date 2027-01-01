import { act, renderHook } from "@testing-library/react";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { useDictation } from "@/lib/use-dictation";

class FakeSpeech {
  static last: FakeSpeech;
  onresult: ((ev: unknown) => void) | null = null;
  onerror: ((ev: { error?: string }) => void) | null = null;
  onend: (() => void) | null = null;
  start = vi.fn();
  stop = vi.fn(() => this.onend?.());
  abort = vi.fn();
  constructor() {
    FakeSpeech.last = this;
  }
  say(...pieces: string[]) {
    this.onresult?.({ resultIndex: 0, results: pieces.map((transcript) => ({ isFinal: true, 0: { transcript } })) });
  }
}

describe("speaking into a text box (CAP-7)", () => {
  beforeEach(() => void vi.stubGlobal("SpeechRecognition", FakeSpeech));
  afterEach(() => void vi.unstubAllGlobals());

  it("adds what's said to what was typed, and stops", () => {
    const onText = vi.fn();
    const { result } = renderHook(() => useDictation("Fixed the gate,", onText));
    expect(result.current.available).toBe(true);
    act(() => result.current.start());
    expect(result.current.listening).toBe(true);
    act(() => FakeSpeech.last.say("then", " the latch"));
    expect(onText).toHaveBeenLastCalledWith("Fixed the gate, then the latch");
    act(() => result.current.stop());
    expect(result.current.listening).toBe(false);
  });

  it("drops words that arrive after it's cancelled, and says when the microphone is refused", () => {
    const onText = vi.fn();
    const { result } = renderHook(() => useDictation("", onText));
    act(() => result.current.start());
    act(() => FakeSpeech.last.onerror?.({ error: "not-allowed" }));
    expect(result.current.error).toContain("Microphone access was denied");
    act(() => result.current.cancel());
    act(() => FakeSpeech.last.say("late words"));
    expect(onText).not.toHaveBeenCalled();
  });

  it("isn't offered where the browser can't", () => {
    vi.unstubAllGlobals();
    expect(renderHook(() => useDictation("", vi.fn())).result.current.available).toBe(false);
  });
});
