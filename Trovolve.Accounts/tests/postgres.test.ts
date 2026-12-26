import assert from "node:assert/strict";
import { test } from "node:test";
import { migrate } from "../src/migrations.ts";
import { database, transactions } from "../src/postgres.ts";
import { emptyDatabase } from "./database.ts";

/** A pool whose one connection writes down what it is asked, and fails at the texts given. */
function pool(...failing: string[]) {
  const asked: string[] = [];
  const released: unknown[] = [];
  const connection = {
    query: async (text: string) => {
      asked.push(text);
      if (failing.includes(text)) throw new Error(`${text} failed`);
      return { rows: [{ text }] };
    },
    release: (error?: Error) => void released.push(error?.message),
  };
  return { asked, released, transaction: transactions({ connect: async () => connection }) };
}

test("work that succeeds is kept", async () => {
  const { asked, released, transaction } = pool();
  assert.deepEqual(await transaction((query) => query("a")), [{ text: "a" }]);
  assert.deepEqual(asked, ["begin", "a", "commit"]);
  assert.deepEqual(released, [undefined]);
});

test("work that fails is put back, and says why", async () => {
  const { asked, released, transaction } = pool("a");
  await assert.rejects(transaction((query) => query("a")), { message: "a failed" });
  assert.deepEqual(asked, ["begin", "a", "rollback"]);
  assert.deepEqual(released, [undefined]);
});

test("a connection that cannot put its work back is not used again", async () => {
  const { released, transaction } = pool("a", "rollback");
  await assert.rejects(transaction((query) => query("a")), { message: "a failed" });
  assert.deepEqual(released, ["rollback failed"]);
});

test("one thing asked by itself takes one trip", async () => {
  const asked: unknown[] = [];
  const { query, transaction } = database({
    query: async (text, values) => ({ rows: [asked.push([text, values])] }),
    connect: async () => ({ query: async (text) => ({ rows: [asked.push(text)] }), release: () => {} }),
  });
  assert.deepEqual(await query("a", [1]), [1]);
  assert.deepEqual(asked, [["a", [1]]]);
  await transaction((on) => on("b"));
  assert.deepEqual(asked.slice(1), ["begin", "b", "commit"]);
});

test("a database is given the changes it has not had, in order, once each", async () => {
  const { transaction, query } = emptyDatabase();
  const [one, two, three] = ["001", "002", "003"].map((name) => ({ name, sql: `create table t${name} (id int); create index on t${name} (id)` }));
  assert.deepEqual(await migrate(transaction, [two!, one!]), ["001", "002"]);
  assert.deepEqual(await migrate(transaction, [one!, two!, three!]), ["003"]);
  assert.deepEqual(await migrate(transaction, [one!, two!, three!]), []);
  assert.equal((await query("select 1 from migrations")).length, 3);
});

test("changes that fail part way leave the database as it was", async () => {
  const { transaction, query } = emptyDatabase();
  await assert.rejects(migrate(transaction, [{ name: "1", sql: "create table a (id int)" }, { name: "2", sql: "nonsense" }]));
  assert.deepEqual(await query("select tablename from pg_tables where schemaname = 'public'"), []);
});
