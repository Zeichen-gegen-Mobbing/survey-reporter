// Creates src/SurveyReporter.Api/local.settings.json from the sample if it is missing.
// local.settings.json is ignored by git because developers may add secrets to it.
import { copyFileSync, existsSync } from 'node:fs';
import { join } from 'node:path';

const apiDir = join(import.meta.dirname, '..', 'src', 'SurveyReporter.Api');
const settings = join(apiDir, 'local.settings.json');

if (!existsSync(settings)) {
  copyFileSync(join(apiDir, 'local.settings.sample.json'), settings);
  console.log('Created src/SurveyReporter.Api/local.settings.json from the sample.');
}
