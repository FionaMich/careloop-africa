// Minimal typings for the parts of @openmrs/esm-framework this module uses, so `tsc --noEmit` and the tests run on a
// laptop without the OpenMRS tooling installed. The real package replaces this file when `npm install` runs.
declare module '@openmrs/esm-framework' {
  export enum Type { String = 'String', Number = 'Number', Boolean = 'Boolean' }
  export function defineConfigSchema(moduleName: string, schema: object): void;
  export function useConfig<T>(): T;
  export function usePatient(uuid?: string): { patientUuid: string | null; isLoading: boolean };
  export function showSnackbar(opts: { title: string; subtitle?: string; kind?: 'success' | 'error' | 'warning' | 'info' }): void;
  export function getAsyncLifecycle(load: () => Promise<{ default: unknown }>, options: { featureName: string; moduleName: string }): () => Promise<unknown>;
  export function getSyncLifecycle(component: unknown, options: { featureName: string; moduleName: string }): () => Promise<unknown>;
  export function navigate(opts: { to: string }): void;
}
declare const require: { context: (dir: string, deep: boolean, filter: RegExp, mode: string) => unknown };
