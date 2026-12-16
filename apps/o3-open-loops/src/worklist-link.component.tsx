import React from 'react';
import { navigate } from '@openmrs/esm-framework';
import { styles } from './styles';

export function WorklistLink() {
  return <a href="${openmrsSpaBase}/open-loops" style={styles.link} onClick={(e) => { e.preventDefault(); navigate({ to: '${openmrsSpaBase}/open-loops' }); }}>Open loops</a>;
}
