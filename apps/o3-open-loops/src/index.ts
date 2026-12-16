// Entry point the OpenMRS 3 app shell loads. routes.json says where each component appears.
import { defineConfigSchema, getAsyncLifecycle, getSyncLifecycle } from '@openmrs/esm-framework';
import { configSchema } from './config-schema';
import { WorklistLink } from './worklist-link.component';

export const moduleName = '@careloop-africa/esm-open-loops-app';
const options = { featureName: 'open-loops', moduleName };

export const importTranslation = require.context('../translations', false, /.json$/, 'lazy');

export function startupApp() {
  defineConfigSchema(moduleName, configSchema);
}

export const openLoopsPanel = getAsyncLifecycle(() => import('./open-loops-panel.component'), options);
export const worklist = getAsyncLifecycle(() => import('./worklist.component'), options);
export const worklistLink = getSyncLifecycle(WorklistLink, options);
