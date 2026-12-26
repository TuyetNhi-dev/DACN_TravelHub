import { programNote, type TourProgram } from "@/lib/booking/tour-program";

/** The program sold with a tour order: day by day, then what the price includes and leaves out. */
export function TourProgramSection({ program }: { program: TourProgram }) {
  const note = programNote(program);
  return (
    <section className="sh-panel" aria-labelledby="tour-program-title">
      <h2 id="tour-program-title">Chương trình tour</h2>
      {note && <p className="sh-hint" role="note">{note}</p>}
      {program.itinerary.length > 0 && (
        <ol className="sh-program-days">
          {program.itinerary.map(day => (
            <li key={day.dayNumber}>
              <strong>Ngày {day.dayNumber}: {day.title}</strong>
              {day.description && <p>{day.description}</p>}
            </li>
          ))}
        </ol>
      )}
      <ProgramList title="Giá tour bao gồm" lines={program.included} />
      <ProgramList title="Không bao gồm" lines={program.excluded} />
    </section>
  );
}

function ProgramList({ title, lines }: { title: string; lines: string[] }) {
  if (lines.length === 0) return null;
  return (
    <>
      <h3>{title}</h3>
      <ul>{lines.map(line => <li key={line}>{line}</li>)}</ul>
    </>
  );
}
