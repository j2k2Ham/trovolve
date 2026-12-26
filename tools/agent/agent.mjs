// node tools/agent/agent.mjs <notices|ping>, or <check|start|stop|status> <decoders|accounts> [--only <ticket>]: see README.md.
import { writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { roleOf } from './rules.mjs';
import { Halt, createRunner } from './runner.mjs';
import { addNotice, base, createSystem, noCompanion, openCompanion, readConfig, takeNotices } from './system.mjs';

const [command, name, only, number] = process.argv.slice(2);
const config = readConfig();
const alone = {
  notices: openCompanion,
  'next-notice': async () => console.log(await takeNotices()),
  ping() {
    addNotice('Trovolve: a test of the ticket agents\' notices. Nothing to do.');
    console.log(noCompanion() ? `Kept, but ${noCompanion()}` : 'Handed to the companion. It reaches the phone only while you are not typing in its window.');
  },
};
if (Object.hasOwn(alone, command ?? '')) await alone[command]();
else await work();

async function work() {
  if (!['check', 'start', 'stop', 'status'].includes(command) || !Object.hasOwn(config.agents, name) || (only !== undefined && !(command === 'start' && only === '--only' && /^\d+$/.test(number)))) {
    console.error(`Use: node tools/agent/agent.mjs <check|start|stop|status> <${Object.keys(config.agents).join('|')}> [--only <ticket>, with start], or notices, or ping`);
    process.exit(2);
  }
  const role = roleOf(process.platform);
  const key = `${name}-${role}`;
  const io = createSystem(`${key}.log`);

  if (command === 'stop') {
    writeFileSync(join(base, `${key}.stop`), '');
    console.log('It stops once the tickets it is on are finished. To stop at once, press Ctrl+C where it runs; started again, it carries on.');
  } else if (command === 'status') {
    const state = io.read(`${key}.json`);
    console.log(state && io.alive(state.pid) ? `Running (process ${state.pid}).` : 'Not running.');
    for (const job of state?.jobs ?? []) console.log(`#${job.issue} ${job.title}: ${job.phase}${job.pr ? `, pull request #${job.pr}` : ''}`);
    console.log(`Its log: ${join(base, `${key}.log`)}`);
  } else {
    try {
      if (noCompanion()) io.log(`Questions will not reach the phone, as ${noCompanion()}`);
      const runner = createRunner({ io, config, name, role });
      if (!(command === 'check' ? await runner.check() : ((await runner.start(only && Number(number))), true))) process.exitCode = 1;
    } catch (error) {
      io.log(error instanceof Halt ? error.message : `Stopped by an error. Started again, it carries on. ${error.stack}`);
      process.exitCode = 1;
    }
  }
}
