import Box from '@mui/material/Box';
import Button from '@mui/material/Button';
import TextField from '@mui/material/TextField';
import { useRef, useState } from 'react';
import type { SchoolClass } from '../classes/classPath';
import type { ClassReport, ReportQuestion } from './reportTypes';
import { useReportDownload } from './useReportDownload';

const replacement = '[Name entfernt]';

interface Answer {
  text: string;
  isRemoved: boolean;
}

/** Edits the free text only in memory (NFR-21), then downloads the report with it. */
export function FreeTextReview({
  report,
  schoolClass,
}: {
  report: ClassReport;
  schoolClass: SchoolClass;
}) {
  const { download, isCreating, message } = useReportDownload(schoolClass);
  /** Per question of the report. */
  const [answers, setAnswers] = useState<Answer[][]>(() =>
    report.questions.map(({ freeTexts }) =>
      freeTexts.map((text) => ({ text, isRemoved: false })),
    ),
  );

  const change = (question: number, index: number, next: Partial<Answer>) =>
    setAnswers((current) =>
      current.map((texts, i) =>
        i === question
          ? texts.map((answer, j) =>
              j === index ? { ...answer, ...next } : answer,
            )
          : texts,
      ),
    );

  const reviewed = (): ClassReport => ({
    ...report,
    questions: report.questions.map((question, index) => ({
      ...question,
      freeTexts: answers[index]!.filter(
        ({ text, isRemoved }) => !isRemoved && text.trim(),
      ).map(({ text }) => text.trim()),
    })),
  });

  return (
    <Box sx={{ maxWidth: 900 }}>
      {answers.some((texts) => texts.length > 0) ? (
        <p>
          Entferne Namen, bevor die Lehrkraft den Bericht bekommt. Änderungen
          werden nicht gespeichert und gehen verloren, wenn du die Seite
          verlässt.
        </p>
      ) : (
        <p>Der Bericht enthält keine Freitexte.</p>
      )}
      {report.questions.map(
        (question, index) =>
          answers[index]!.length > 0 && (
            <Box component="section" key={index} aria-label={titleOf(question)}>
              <h3>{titleOf(question)}</h3>
              {answers[index]!.map((answer, position) => (
                <AnswerEditor
                  key={position}
                  label={`Antwort ${position + 1}`}
                  answer={answer}
                  onChange={(next) => change(index, position, next)}
                />
              ))}
            </Box>
          ),
      )}
      <Button
        variant="contained"
        disabled={isCreating}
        onClick={() => void download(reviewed())}
        sx={{ mt: 3 }}
      >
        Bericht herunterladen
      </Button>
      <Box
        role="status"
        sx={{ mt: 0.75, fontSize: 14, color: 'text.secondary' }}
      >
        {message}
      </Box>
    </Box>
  );
}

const titleOf = ({ text, type }: ReportQuestion) =>
  type === 'FreeText' ? text : `${text} – andere`;

function AnswerEditor({
  label,
  answer: { text, isRemoved },
  onChange,
}: {
  label: string;
  answer: Answer;
  onChange: (next: Partial<Answer>) => void;
}) {
  const input = useRef<HTMLTextAreaElement>(null);

  function replaceSelection() {
    const { value, selectionStart, selectionEnd } = input.current!;
    if (selectionStart !== selectionEnd) {
      onChange({
        text:
          value.slice(0, selectionStart) +
          replacement +
          value.slice(selectionEnd),
      });
    }
  }

  const box = {
    border: 1,
    borderColor: 'divider',
    borderRadius: 1,
    px: 1.5,
    py: 1,
    my: 1,
  };
  const linkButton = { textTransform: 'none' };

  if (isRemoved) {
    return (
      <Box
        sx={{
          ...box,
          display: 'flex',
          alignItems: 'center',
          justifyContent: 'space-between',
          bgcolor: 'grey.100',
          color: 'text.secondary',
        }}
      >
        Antwort kommt nicht in den Bericht.
        <Button
          size="small"
          sx={linkButton}
          onClick={() => onChange({ isRemoved: false })}
        >
          Wiederherstellen
        </Button>
      </Box>
    );
  }
  return (
    <Box sx={box}>
      <TextField
        multiline
        fullWidth
        minRows={2}
        value={text}
        onChange={(event) => onChange({ text: event.target.value })}
        inputRef={input}
        slotProps={{ htmlInput: { 'aria-label': label } }}
      />
      <Button size="small" sx={linkButton} onClick={replaceSelection}>
        Markierten Text durch „{replacement}“ ersetzen
      </Button>
      <Button
        size="small"
        sx={linkButton}
        onClick={() => onChange({ isRemoved: true })}
      >
        Antwort weglassen
      </Button>
    </Box>
  );
}
