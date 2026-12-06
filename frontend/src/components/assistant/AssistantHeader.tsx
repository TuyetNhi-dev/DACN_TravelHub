import { Icon } from "@/components/ui/Icon";
import { ASSISTANT_TITLE } from "@/lib/assistant";
import { AssistantAvatar } from "./AssistantAvatar";

interface AssistantHeaderProps {
  titleId: string;
  canClear: boolean;
  expanded: boolean;
  onClear: () => void;
  onToggleExpand: () => void;
  onClose: () => void;
}

/** Title bar. The expand button only shows on desktop: phones always get the full screen. */
export function AssistantHeader({ titleId, canClear, expanded, onClear, onToggleExpand, onClose }:
  AssistantHeaderProps) {
  return (
    <header className="assistant-head">
      <AssistantAvatar size={40} />
      <div>
        <h2 id={titleId}>{ASSISTANT_TITLE}</h2>
        <p>Thử nghiệm · tư vấn tour và chính sách</p>
      </div>
      {canClear && (
        <button type="button" className="assistant-icon-btn" onClick={onClear} aria-label="Xóa cuộc trò chuyện"
          title="Xóa cuộc trò chuyện">
          <Icon name="trash" size={18} />
        </button>
      )}
      <button type="button" className="assistant-icon-btn assistant-expand" onClick={onToggleExpand}
        aria-pressed={expanded} aria-label={expanded ? "Thu nhỏ khung trợ lý" : "Phóng to toàn màn hình"}
        title={expanded ? "Thu nhỏ" : "Phóng to"}>
        <Icon name={expanded ? "shrink" : "expand"} size={18} />
      </button>
      <button type="button" className="assistant-icon-btn" onClick={onClose} aria-label="Đóng trợ lý" title="Đóng">
        <Icon name="close" size={18} />
      </button>
    </header>
  );
}
