import Link from "next/link";
import type { AuditFinding } from "@/types/admin-assistant";

const SEVERITY_LABELS = { high: "Mức cao", medium: "Mức vừa", low: "Mức thấp" } as const;

function Finding({ finding }: { finding: AuditFinding }) {
  return (
    <li className={`adm-review-finding is-${finding.severity}`}>
      <p className="adm-briefing-priority">{SEVERITY_LABELS[finding.severity]}</p>
      <h3>{finding.title}</h3>
      <p>{finding.explanation}</p>
      <table className="sh-table adm-review-evidence">
        <caption className="sr-only">Dòng nhật ký làm bằng chứng</caption>
        <thead>
          <tr><th scope="col">Thời điểm</th><th scope="col">Người thao tác</th><th scope="col">Nội dung</th></tr>
        </thead>
        <tbody>
          {finding.evidence.map((line, index) => (
            <tr key={index}><td>{line.at}</td><td>{line.actor}</td><td>{line.text}</td></tr>
          ))}
        </tbody>
      </table>
      <Link href={finding.card.url}>{finding.card.title}</Link>
    </li>
  );
}

export function ReviewFindings({ findings }: { findings: AuditFinding[] }) {
  return (
    <ol className="adm-review-list">
      {findings.map((finding, index) => <Finding key={`${finding.kind}:${index}`} finding={finding} />)}
    </ol>
  );
}
