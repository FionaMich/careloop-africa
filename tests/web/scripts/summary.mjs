// Turns Playwright's JSON report and Selenium's JUnit XML into one Markdown table for the CI job summary and the
// nightly issue. Usage: node scripts/summary.mjs [results.json] [junit.xml]. Exit code 1 when anything failed.
import { readFileSync, existsSync } from 'node:fs';

const [pwFile = 'test-results/results.json', junitFile = '../selenium/results/junit.xml'] = process.argv.slice(2);
const rows = [];
const problems = [];

if (existsSync(pwFile)) {
  const report = JSON.parse(readFileSync(pwFile, 'utf8'));
  const specs = [];
  const walk = (suite) => { specs.push(...(suite.specs ?? [])); (suite.suites ?? []).forEach(walk); };
  report.suites.forEach(walk);
  const tests = specs.flatMap((s) => s.tests.map((t) => ({ title: s.title, file: s.file, status: t.status, tags: s.tags ?? [] })));
  const count = (st) => tests.filter((t) => t.status === st).length;
  rows.push(['Playwright', tests.length, count('expected'), count('unexpected'), count('flaky'), count('skipped'), `${Math.round(report.stats.duration / 1000)} s`]);
  for (const t of tests.filter((x) => x.status === 'unexpected' || x.status === 'flaky')) {
    problems.push(`- ${t.status === 'flaky' ? 'flaky (passed on retry)' : 'failed'}: ${t.file} › ${t.title}${t.tags.length ? ' ' + t.tags.join(' ') : ''}`);
  }
}

if (existsSync(junitFile)) {
  const xml = readFileSync(junitFile, 'utf8');
  const attr = (name) => Number((xml.match(new RegExp(`<testsuite[^>]*\\b${name}="([\\d.]+)"`)) ?? [])[1] ?? 0);
  const total = attr('tests'), failed = attr('failures') + attr('errors'), skipped = attr('skipped');
  rows.push(['Selenium', total, total - failed - skipped, failed, 0, skipped, `${Math.round(attr('time'))} s`]);
  for (const m of xml.matchAll(/<testcase[^>]*name="([^"]+)"[^>]*>\s*<(failure|error)/g)) problems.push(`- failed: selenium › ${m[1]}`);
}

if (!rows.length) { console.log('No test results found.'); process.exit(1); }
console.log('| Suite | Tests | Passed | Failed | Flaky | Skipped | Time |\n| --- | --- | --- | --- | --- | --- | --- |');
for (const r of rows) console.log(`| ${r.join(' | ')} |`);
console.log(problems.length ? `\n${problems.join('\n')}` : '\nEvery browser test passed on its first try.');
process.exit(rows.some((r) => r[3] > 0) ? 1 : 0);
