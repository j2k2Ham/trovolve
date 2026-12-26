// The account's stand-in servers by themselves, for the phone apps' self-checks on GitHub: node accounts-server.mjs 47990
import { AccountServers } from './fixtures/accounts.ts';

console.log(`The account's stand-in servers answer at ${await new AccountServers().start(Number(process.argv[2]))}`);
