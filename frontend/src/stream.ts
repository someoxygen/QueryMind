export async function readEvents(
  stream: ReadableStream<Uint8Array>,
  receive: (kind: string, data: Record<string, unknown>) => void,
) {
  const reader = stream.getReader(),
    decoder = new TextDecoder();
  let pending = "";
  try {
    while (true) {
      const { done, value } = await reader.read();
      if (done) break;
      pending += decoder.decode(value, { stream: true });
      let split: number;
      while ((split = pending.indexOf("\n\n")) >= 0) {
        const event = pending.slice(0, split);
        pending = pending.slice(split + 2);
        const lines = event.split("\n"),
          kind = lines.find((s) => s.startsWith("event: "))?.slice(7);
        const data = lines
          .filter((s) => s.startsWith("data: "))
          .map((s) => s.slice(6))
          .join("\n");
        if (kind && data) receive(kind, JSON.parse(data));
      }
    }
  } finally {
    reader.releaseLock();
  }
}
