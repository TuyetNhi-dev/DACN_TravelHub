import { FlightTabs } from "./FlightTabs";
import { FlightSandboxSearch } from "./FlightSandboxSearch";

export function FlightSandboxPage() {
  return (
    <main id="main-content" className="sf">
      <section className="sf-hero"><div className="container">
        <FlightTabs current="sandbox" />
        <span className="kicker">SÀIHÀNH · DUFFEL TEST MODE</span>
        <h1>Thử tìm chuyến bay<br /><em>trong sandbox.</em></h1>
        <p>Dùng dữ liệu thử nghiệm để kiểm tra tích hợp tìm chuyến; kết quả không phải giá hoặc lịch bay thực tế.</p>
        <p>Cần Duffel test token ở backend; cách cấu hình có trong docs/setup/flight-search-sandbox.md.</p>
      </div></section>
      <div className="container sf-body">
        <FlightSandboxSearch />
      </div>
    </main>
  );
}
