import React from 'react';
import { navigate } from '@openmrs/esm-framework';

/** Sits in the shell's left navigation on the home page, so it is drawn like the shell's own items (Carbon side-nav link). */
const navItem: React.CSSProperties = { display: 'block', padding: '8px 16px', minHeight: 32, fontSize: 14, fontWeight: 600, color: '#161616', textDecoration: 'none', lineHeight: '18px' };

export function WorklistLink() {
  return <a href="${openmrsSpaBase}/open-loops" style={navItem} onClick={(e) => { e.preventDefault(); navigate({ to: '${openmrsSpaBase}/open-loops' }); }}>Open loops</a>;
}
