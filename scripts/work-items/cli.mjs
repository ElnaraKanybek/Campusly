// Usage (from the repo root):
//   node scripts/work-items/cli.mjs render                 -> writes docs/work-items.md
//   node scripts/work-items/cli.mjs check                  -> validates owners, gh auth, and assignability (no writes)
//   node scripts/work-items/cli.mjs create [--project] [--close-done]
//        creates labels, one parent issue per story, one sub-issue per task, assigns each, links sub-issues.
//        Idempotent: issues are matched by exact title and reused. --project also adds everything to a
//        GitHub Project owned by the signed-in user. --close-done closes tasks whose status is 'done'.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
// `--m4` selects the Milestone 4 set (items-m4.mjs) and renders to docs/work-items-m4.md.
const milestone4 = process.argv.includes('--m4');
const { owners, projectTitle, repo, stories } = await import(milestone4 ? './items-m4.mjs' : './items.mjs');

const areaNames = {
  identity: 'Identity', users: 'Users', categories: 'Categories', listings: 'Listings', inventory: 'Inventory',
  filters: 'Filters', search: 'Search', media: 'Media', messaging: 'Messaging',
  security: 'Security', 'profile-picture': 'Profile picture', governance: 'Governance'
};
const layerNames = { Domain: 'Domain', Data: 'Data', Api: 'Api', Client: 'Frontend client', Tests: 'Tests', Docs: 'Docs' };

const ownerOf = (story, task) => task?.owner ?? (task?.layer === 'Client' && owners.client ? owners.client : owners[story.area]);
const taskTitle = (story, task) => `${areaNames[story.area]} · ${layerNames[task.layer]}: ${task.title}`;

function storyBody(story, taskRefs) {
  return [
    `**User story:** ${story.story}`,
    '',
    '## Description',
    story.context,
    '',
    '## Acceptance criteria',
    ...story.acceptance.map(a => `- [ ] ${a}`),
    '',
    '## Tasks',
    ...story.tasks.map((task, i) => `- [${task.status === 'done' ? 'x' : ' '}] ${taskRefs?.[i] ? `#${taskRefs[i]} ` : ''}${layerNames[task.layer]}: ${task.title}`),
    '',
    `**Assignee:** @${ownerOf(story)}`
  ].join('\n');
}

function taskBody(story, task, parentNumber) {
  return [
    parentNumber ? `Part of #${parentNumber}: ${story.title}` : `Part of: ${story.title}`,
    '',
    `**Layer:** ${layerNames[task.layer]}`,
    '',
    '## Description',
    task.description,
    '',
    '## Done when',
    ...task.done.map(d => `- [${task.status === 'done' ? 'x' : ' '}] ${d}`),
    ...(task.evidence.length ? ['', '## Implementation', ...task.evidence.map(e => `- \`${e}\``)] : []),
    '',
    `**Status:** ${task.status === 'done' ? 'implemented' : 'to do'}`,
    `**Assignee:** @${ownerOf(story, task)}`
  ].join('\n');
}

function render() {
  const lines = [
    milestone4 ? '# Work items: Milestone 4 (Security)' : '# Work items',
    '',
    `Generated from \`scripts/work-items/items.mjs\` by \`node scripts/work-items/cli.mjs render\`. Published as GitHub Issues in \`${repo}\`: one parent **User Story** per service area, with one **sub-issue per task**.`,
    '',
    '| User story | Area | Assignee | Tasks done |',
    '|---|---|---|---|',
    ...stories.map(s => `| ${s.title} | ${areaNames[s.area]} | @${ownerOf(s)} | ${s.tasks.filter(t => t.status === 'done').length}/${s.tasks.length} |`),
    ''
  ];
  for (const story of stories) {
    lines.push(`## ${story.title}`, '', storyBody(story).replace('## Description', '### Description').replace('## Acceptance criteria', '### Acceptance criteria').replace('## Tasks', '### Tasks'), '');
    lines.push('| # | Layer | Task | Assignee | Status |', '|---|---|---|---|---|');
    story.tasks.forEach((task, i) => lines.push(`| ${i + 1} | ${layerNames[task.layer]} | ${task.title} | @${ownerOf(story, task)} | ${task.status === 'done' ? 'Done' : 'To do'} |`));
    lines.push('');
  }
  const output = milestone4 ? 'docs/work-items-m4.md' : 'docs/work-items.md';
  fs.writeFileSync(output, lines.join('\n'));
  console.log(`wrote ${output}`);
}

function gh(args, input) {
  return execFileSync('gh', args, { encoding: 'utf8', input, stdio: ['pipe', 'pipe', 'pipe'] }).trim();
}

function withBodyFile(body, fn) {
  const file = path.join(fs.mkdtempSync(path.join(os.tmpdir(), 'campusly-wi-')), 'body.md');
  fs.writeFileSync(file, body);
  try { return fn(file); } finally { fs.rmSync(path.dirname(file), { recursive: true, force: true }); }
}

function check() {
  const missing = Object.entries(owners).filter(([k, v]) => k !== 'client' && (!v || v === 'TODO')).map(([k]) => k);
  if (missing.length) throw new Error(`Set owners in scripts/work-items/items.mjs for: ${missing.join(', ')}`);
  gh(['auth', 'status']);
  gh(['api', `repos/${repo}`, '--jq', '.full_name']);
  for (const user of new Set(Object.values(owners).filter(Boolean))) {
    try { gh(['api', `repos/${repo}/assignees/${user}`]); }
    catch { throw new Error(`@${user} cannot be assigned in ${repo} (not a collaborator, or a typo).`); }
  }
  console.log(`ok: ${stories.length} stories, ${stories.reduce((n, s) => n + s.tasks.length, 0)} tasks, assignees valid`);
}

function ensureLabels() {
  const labels = [
    ['user story', '1d76db', 'Parent work item: a feature / user story'],
    ['task', 'c5def5', 'Technical sub-task of a user story'],
    ...Object.values(areaNames).map(a => [`area: ${a.toLowerCase()}`, 'fbca04', `${a} service area`]),
    ...Object.values(layerNames).map(l => [`layer: ${l.toLowerCase()}`, '0e8a16', `${l} layer`])
  ];
  for (const [name, color, description] of labels) {
    gh(['label', 'create', name, '--repo', repo, '--color', color, '--description', description, '--force']);
  }
}

const existing = new Map();
function loadExisting() {
  const issues = JSON.parse(gh(['issue', 'list', '--repo', repo, '--state', 'all', '--limit', '1000', '--json', 'number,title']));
  for (const issue of issues) existing.set(issue.title, issue.number);
}

function upsertIssue(title, body, labels, assignee) {
  if (existing.has(title)) {
    const number = existing.get(title);
    withBodyFile(body, file => gh(['issue', 'edit', String(number), '--repo', repo, '--body-file', file]));
    console.log(`  reuse #${number} ${title}`);
    return number;
  }
  const url = withBodyFile(body, file => gh(['issue', 'create', '--repo', repo, '--title', title, '--body-file', file,
    ...labels.flatMap(l => ['--label', l]), '--assignee', assignee]));
  const number = Number(url.split('/').pop());
  existing.set(title, number);
  console.log(`  create #${number} ${title}`);
  return number;
}

function linkSubIssue(parent, child) {
  const childId = gh(['api', `repos/${repo}/issues/${child}`, '--jq', '.id']);
  const linked = JSON.parse(gh(['api', `repos/${repo}/issues/${parent}/sub_issues`, '--paginate']));
  if (linked.some(i => i.number === child)) return;
  gh(['api', '-X', 'POST', `repos/${repo}/issues/${parent}/sub_issues`, '-F', `sub_issue_id=${childId}`]);
}

function create({ project, closeDone }) {
  check();
  ensureLabels();
  loadExisting();
  const created = [];
  for (const story of stories) {
    console.log(story.title);
    const areaLabel = `area: ${areaNames[story.area].toLowerCase()}`;
    const parent = upsertIssue(story.title, storyBody(story), ['user story', areaLabel], ownerOf(story));
    const refs = story.tasks.map(task => {
      const number = upsertIssue(taskTitle(story, task), taskBody(story, task, parent),
        ['task', areaLabel, `layer: ${layerNames[task.layer].toLowerCase()}`], ownerOf(story, task));
      linkSubIssue(parent, number);
      if (closeDone && task.status === 'done') {
        gh(['issue', 'close', String(number), '--repo', repo, '--reason', 'completed', '--comment', `Implemented: ${task.evidence.map(e => `\`${e}\``).join(', ')}`]);
      }
      return number;
    });
    withBodyFile(storyBody(story, refs), file => gh(['issue', 'edit', String(parent), '--repo', repo, '--body-file', file]));
    created.push(parent, ...refs);
  }
  if (project) {
    const me = gh(['api', 'user', '--jq', '.login']);
    const projects = JSON.parse(gh(['project', 'list', '--owner', me, '--format', 'json']));
    let number = projects.projects.find(p => p.title === projectTitle)?.number;
    if (!number) number = JSON.parse(gh(['project', 'create', '--owner', me, '--title', projectTitle, '--format', 'json'])).number;
    for (const issue of created) {
      gh(['project', 'item-add', String(number), '--owner', me, '--url', `https://github.com/${repo}/issues/${issue}`]);
    }
    console.log(`project: https://github.com/users/${me}/projects/${number}`);
  }
  console.log(`done: ${created.length} issues`);
}

const [command, ...flags] = process.argv.slice(2);
try {
  if (command === 'render') render();
  else if (command === 'check') check();
  else if (command === 'create') create({ project: flags.includes('--project'), closeDone: flags.includes('--close-done') });
  else { console.error('usage: node scripts/work-items/cli.mjs render | check | create [--project] [--close-done]'); process.exit(2); }
} catch (error) {
  console.error(error.stderr?.toString() || error.message);
  process.exit(1);
}
