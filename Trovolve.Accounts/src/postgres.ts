/** Asks the database one thing. With no values, the text may hold several statements. */
export type Query = <Row>(text: string, values?: unknown[]) => Promise<Row[]>;

/** Does a piece of work in the database whole: all of it is kept or, should any of it fail, none. */
export type Transaction = <T>(work: (query: Query) => Promise<T>) => Promise<T>;

/** A database: one thing asked by itself, or a piece of work done whole. */
export interface Database {
  /** One statement, which Postgres does whole by itself: one trip there and back, where a transaction takes three. */
  query: Query;
  transaction: Transaction;
}

/** What is used of node-postgres' pool. */
export interface ConnectionPool {
  query(text: string, values?: unknown[]): Promise<{ rows: unknown[] }>;
  connect(): Promise<{ query(text: string, values?: unknown[]): Promise<{ rows: unknown[] }>; release(error?: Error): void }>;
}

/** A database over a pool of connections. */
export const database = (pool: ConnectionPool): Database => ({
  query: async <Row>(text: string, values?: unknown[]) => (await pool.query(text, values)).rows as Row[],
  transaction: transactions(pool),
});

/** Transactions over a pool of connections. */
export function transactions(pool: Pick<ConnectionPool, "connect">): Transaction {
  return async (work) => {
    const connection = await pool.connect();
    try {
      await connection.query("begin");
      const done = await work(async <Row>(text: string, values?: unknown[]) => (await connection.query(text, values)).rows as Row[]);
      await connection.query("commit");
      connection.release();
      return done;
    } catch (error) {
      // A connection that cannot even roll back is thrown away, not handed to the next request part way through.
      await connection.query("rollback").then(() => connection.release(), (failed: Error) => connection.release(failed));
      throw error;
    }
  };
}
