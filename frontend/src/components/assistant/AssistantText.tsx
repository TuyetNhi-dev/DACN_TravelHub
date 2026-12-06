import { replyBlocks } from "@/lib/assistant";

/** The model's reply as paragraphs and simple lists. Always React text, never HTML. */
export function AssistantText({ text }: { text: string }) {
  return (
    <div className="assistant-text">
      {replyBlocks(text).map((block, index) => {
        if (block.kind === "paragraph") return <p key={index}>{block.text}</p>;
        const items = block.items.map((item, i) => <li key={i}>{item}</li>);
        return block.kind === "steps" ? <ol key={index}>{items}</ol> : <ul key={index}>{items}</ul>;
      })}
    </div>
  );
}
