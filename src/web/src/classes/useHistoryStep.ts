import { useCallback, useEffect, useState } from 'react';

/**
 * Something that opens as its own step in the browser history, so that the browser's back button closes it.
 * The history gets only a random ID: the value stays in memory, because the history is stored on disk.
 */
export function useHistoryStep<T>(): [
  opened: T | undefined,
  open: (value: T) => void,
  close: () => void,
] {
  const [last, setLast] = useState<{ id: string; value: T }>();
  const [currentId, setCurrentId] = useState<unknown>();

  useEffect(() => {
    const onPopState = ({ state }: PopStateEvent) =>
      setCurrentId((state as { step?: unknown } | null)?.step);
    window.addEventListener('popstate', onPopState);
    return () => window.removeEventListener('popstate', onPopState);
  }, []);

  const open = useCallback((value: T) => {
    const id = crypto.randomUUID();
    window.history.pushState({ step: id }, '');
    setLast({ id, value });
    setCurrentId(id);
  }, []);
  const close = useCallback(() => window.history.back(), []);

  return [last?.id === currentId ? last?.value : undefined, open, close];
}
