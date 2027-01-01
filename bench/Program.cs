using System.Diagnostics; using System.Security.Cryptography; using Whisper.net;
byte[] wav = File.ReadAllBytes(args[0]);
float[] all = new float[(wav.Length-44)/2]; for (int i=0;i<all.Length;i++) all[i]=BitConverter.ToInt16(wav,44+i*2)/32768f;
Console.WriteLine($"OUT cores {Environment.ProcessorCount} audio {all.Length/16000.0:0.0}s");
using var http = new HttpClient();
foreach (var name in new[]{"ggml-tiny.en-q5_1.bin","ggml-base.en-q5_1.bin","ggml-small.en-q5_1.bin"}) {
  byte[] m = await http.GetByteArrayAsync("https://huggingface.co/ggerganov/whisper.cpp/resolve/main/"+name); File.WriteAllBytes(name,m);
  Console.WriteLine($"OUT {name} {m.Length} {Convert.ToHexStringLower(SHA256.HashData(m))}");
  var t=Stopwatch.StartNew(); using var f = WhisperFactory.FromPath(name); Console.WriteLine($"OUT  load {t.ElapsedMilliseconds}ms");
  foreach (int secs in new[]{3,8,14}) foreach (int ctx in new[]{0, Math.Max(256, secs*50+64)}) {
    t.Restart(); var b=f.CreateBuilder().WithLanguage("en").WithThreads(Math.Clamp(Environment.ProcessorCount/2,2,8)); if(ctx>0) b=b.WithAudioContextSize(ctx);
    await using var p=b.Build(); long made=t.ElapsedMilliseconds; var s=""; 
    await foreach (var g in p.ProcessAsync(all.AsMemory(0,Math.Min(all.Length,secs*16000)))) s+=$"[{g.Start.TotalSeconds:0.0}-{g.End.TotalSeconds:0.0}]{g.Text}";
    Console.WriteLine($"OUT  {secs}s ctx {ctx}: {made}+{t.ElapsedMilliseconds-made}ms {s}"); }
}
