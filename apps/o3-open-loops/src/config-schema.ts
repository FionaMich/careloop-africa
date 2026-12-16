import { Type } from '@openmrs/esm-framework';

export const configSchema = {
  careloopBaseUrl: {
    _type: Type.String,
    _default: 'http://localhost:8080',
    _description: 'The CareLoop Africa gateway. The loops service is reached at <base>/loops/v1.',
  },
  closedBy: {
    _type: Type.String,
    _default: 'clinician',
    _description: 'Recorded as the closer of a loop when the panel closes one. A deployment sets this from the signed-in user.',
  },
};

export interface Config { careloopBaseUrl: string; closedBy: string }
