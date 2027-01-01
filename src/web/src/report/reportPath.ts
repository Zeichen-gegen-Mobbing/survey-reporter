import type { SchoolClass } from '../classes/schoolClass';

export const reportPage = '/report';

/** The URL of the page that prepares the report of a class. */
export const reportPath = ({ school, grade, class: name }: SchoolClass) =>
  `${reportPage}?${new URLSearchParams({ school, grade, class: name })}`;
