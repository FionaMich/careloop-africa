// The design tokens live one folder up (apps/design-tokens), shared with the OpenMRS module, so Metro must watch them.
const { getDefaultConfig } = require('expo/metro-config');
const path = require('node:path');
const config = getDefaultConfig(__dirname);
config.watchFolders = [path.resolve(__dirname, '../design-tokens')];
module.exports = config;
