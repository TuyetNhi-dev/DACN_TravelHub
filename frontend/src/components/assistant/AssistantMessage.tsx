import Link from "next/link";
import { Carousel } from "@/components/ui/Carousel";
import { Icon } from "@/components/ui/Icon";
import { ASSISTANT_NAME } from "@/lib/assistant";
import { formatTime } from "@/lib/format";
import type { AssistantLine } from "@/types/assistant";
import { AssistantAvatar } from "./AssistantAvatar";
import { AssistantText } from "./AssistantText";
import { AssistantTourCard } from "./AssistantTourCard";

function SentAt({ sentAt }: { sentAt: string }) {
  return <time className="assistant-time" dateTime={sentAt}>{formatTime(sentAt)}</time>;
}

/** One bubble. The model's text is rendered as React text (never HTML), cards and links from the API. */
export function AssistantMessage({ line, onNavigate }: { line: AssistantLine; onNavigate: () => void }) {
  if (line.role === "user") {
    return (
      <li className="assistant-line is-user">
        <p className="assistant-bubble"><span className="sr-only">Bạn: </span>{line.text}</p>
        <SentAt sentAt={line.sentAt} />
      </li>
    );
  }
  return (
    <li className="assistant-line is-assistant">
      <AssistantAvatar />
      <div className="assistant-reply">
        <div className="assistant-bubble">
          <span className="sr-only">{ASSISTANT_NAME}: </span><AssistantText text={line.text} />
        </div>
        <SentAt sentAt={line.sentAt} />
        {line.tours.length > 0 && (
          <>
            <Carousel label="Tour Hành gợi ý">
              {line.tours.map(card => <AssistantTourCard key={card.tour.id} card={card} onOpen={onNavigate} />)}
            </Carousel>
            <p className="assistant-fine">Giá, lịch và số chỗ trên thẻ lấy trực tiếp từ hệ thống SàiHành.</p>
          </>
        )}
        {line.sources.length > 0 && (
          <ul className="assistant-sources" aria-label="Nguồn">
            {line.sources.map(source => (
              <li key={source.url}><SourceLink source={source} onNavigate={onNavigate} /></li>
            ))}
          </ul>
        )}
      </div>
    </li>
  );
}

/** Site pages close the panel and navigate; outside credits (weather data) open a new tab. */
function SourceLink({ source, onNavigate }: { source: { title: string; url: string }; onNavigate: () => void }) {
  const label = <><Icon name="book" size={13} />{source.title}</>;
  return source.url.startsWith("/")
    ? <Link href={source.url} onClick={onNavigate}>{label}</Link>
    : <a href={source.url} target="_blank" rel="noopener noreferrer">{label}</a>;
}
