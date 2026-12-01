"use client";
import {
  createContext, useContext, useEffect, useRef, useState, type ReactNode, type Ref, type RefObject,
} from "react";
import { DEPARTURE_STORAGE_KEY, regionLabel, regions, validRegion, type Region } from "@/lib/tours/departure-region";
import { Icon } from "@/components/ui/Icon";

interface DepartureContextValue {
  region: Region | null;
  choose: (region: Region) => void;
  open: () => void;
}
const DepartureContext = createContext<DepartureContextValue | null>(null);
export function useDeparture() {
  const value = useContext(DepartureContext);
  if (!value) throw new Error("DepartureProvider missing");
  return value;
}

export function DepartureProvider({ children }: { children: ReactNode }) {
  const { region, choose, open, dialog, sessionChoice, storageWarning } = useDepartureChoice();
  return (
    <DepartureContext.Provider value={{ region, choose, open }}>
      {children}
      {storageWarning && (
        <p className="departure-storage-note" role="status">
          Trình duyệt không cho lưu khu vực; lựa chọn chỉ áp dụng trong phiên này.
        </p>
      )}
      <DepartureDialog ref={dialog} region={region} onChoose={choose}
        onDismiss={() => choose(sessionChoice.current)} />
    </DepartureContext.Provider>
  );
}

/** Gives the page back the scroll setting it had before the dialog opened, once. */
function restoreOverflow(previous: RefObject<string | null>) {
  if (previous.current === null) return;
  document.body.style.overflow = previous.current;
  previous.current = null;
}

/**
 * The chosen region, kept in localStorage when the browser allows it. The first visit (nothing saved) opens the
 * dialog; while it is open the page behind does not scroll.
 */
function useDepartureChoice() {
  const [region, setRegion] = useState<Region | null>(null);
  const dialog = useRef<HTMLDialogElement>(null);
  const previousOverflow = useRef<string | null>(null);
  const sessionChoice = useRef<Region>("all");
  const [storageWarning, setStorageWarning] = useState(false);
  function open() {
    if (!dialog.current || dialog.current.open) return;
    previousOverflow.current = document.body.style.overflow;
    document.body.style.overflow = "hidden";
    dialog.current.showModal();
  }
  function choose(value: Region) {
    sessionChoice.current = value;
    setRegion(value);
    try { localStorage.setItem(DEPARTURE_STORAGE_KEY, value); setStorageWarning(false); }
    catch { setStorageWarning(true); }
    dialog.current?.close();
    restoreOverflow(previousOverflow);
  }
  useEffect(() => {
    let active = true;
    // Hydrate from browser storage without changing the server's first-render markup.
    void Promise.resolve().then(() => {
      if (!active) return;
      let saved: string | null = null;
      try { saved = localStorage.getItem(DEPARTURE_STORAGE_KEY); } catch { /* Session still works. */ }
      const value = validRegion(saved) ? saved : "all";
      sessionChoice.current = value;
      setRegion(value);
      if (!validRegion(saved)) open();
    });
    return () => {
      active = false;
      restoreOverflow(previousOverflow);
    };
  }, []);
  return { region, choose, open, dialog, sessionChoice, storageWarning };
}

interface DepartureDialogProps {
  ref: Ref<HTMLDialogElement>;
  region: Region | null;
  onChoose: (region: Region) => void;
  /** Esc and the close button keep the region chosen earlier in this session. */
  onDismiss: () => void;
}

function DepartureDialog({ ref, region, onChoose, onDismiss }: DepartureDialogProps) {
  return (
    <dialog ref={ref} className="departure-dialog" aria-labelledby="departure-title"
      aria-describedby="departure-description" onCancel={event => { event.preventDefault(); onDismiss(); }}>
      <button className="departure-close" type="button" aria-label="Đóng chọn khu vực" onClick={onDismiss}>
        <Icon name="close" />
      </button>
      <span className="kicker">KHÁM PHÁ VIỆT NAM CÙNG SÀIHÀNH</span>
      <h2 id="departure-title">Bạn muốn khởi hành từ đâu?</h2>
      <p id="departure-description">
        Chọn điểm xuất phát để tìm tour nội địa phù hợp. Bạn có thể đổi lựa chọn bất cứ lúc nào.
      </p>
      <div className="departure-options">
        {regions.map(item => (
          <button type="button" key={item.id} className="departure-option" aria-pressed={region === item.id}
            onClick={() => onChoose(item.id)}>
            <Icon name="map" /><span>{item.label}</span><Icon name="arrow" size={16} />
          </button>
        ))}
      </div>
      <p className="departure-help">Đông Nam Bộ bao gồm TP.HCM. Một số khu vực có thể chưa có tour khởi hành.</p>
      <button className="btn btn-outline departure-skip" type="button" onClick={() => onChoose("all")}>
        Bỏ qua – Xem tất cả tour
      </button>
    </dialog>
  );
}

export function DepartureButton() {
  const { region, open } = useDeparture();
  return <button type="button" className="departure-trigger" onClick={open} aria-haspopup="dialog"
    title={"Đổi khu vực khởi hành: " + regionLabel(region || "all")}
    aria-label={"Đổi khu vực khởi hành: " + regionLabel(region || "all")}>
    <Icon name="map" size={18} /><span>{region === "all" || region === null ? "Khởi hành" : regionLabel(region)}</span>
  </button>;
}
