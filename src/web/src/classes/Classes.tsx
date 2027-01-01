import { useLocation, useNavigate, type Location } from 'react-router';
import { BullyingEvaluation } from './BullyingEvaluation';
import { classPath, useLinkedClass } from './classPath';
import { findClass, type ClassResult, type SchoolClass } from './schoolClass';
import { ClassSelection } from './ClassSelection';

/** The answers of the class in the URL, or else all classes. */
export function Classes({ classes }: { classes: ClassResult[] }) {
  const linked = useLinkedClass();
  const navigate = useNavigate();
  const { search, state } = useLocation() as Location<{
    lastOpened?: SchoolClass;
  } | null>;

  if (linked) {
    return (
      <BullyingEvaluation
        key={classPath(linked)}
        schoolClass={linked}
        result={findClass(classes, linked)}
      />
    );
  }
  return classes.length === 0 ? (
    <p>Es gibt noch keine beendeten Antworten.</p>
  ) : (
    <ClassSelection
      classes={classes}
      lastOpened={state?.lastOpened}
      onOpen={(row) =>
        void navigate(classPath(row), { state: { tableQuery: search } })
      }
    />
  );
}
