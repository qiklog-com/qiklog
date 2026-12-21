export type SqlTokenKind = "keyword" | "string" | "number" | "param" | "comment" | "ident" | "plain";

export interface SqlToken {
  kind: SqlTokenKind;
  text: string;
}

const KEYWORDS = new Set(
  (
    "select from where and or not in is null as on join inner left right outer order by group having top " +
    "insert into values update set delete merge using when matched then output inserted offset rows fetch next only " +
    "asc desc like between exists distinct count sum case end else begin commit transaction with nolock union all"
  ).split(" "),
);

const PATTERN =
  /(--[^\n]*)|('(?:[^']|'')*')|(@[A-Za-z_]\w*)|(\b\d+(?:\.\d+)?\b)|(\[[^\]]+\]|[A-Za-z_]\w*)|([\s\S])/g;

/** A small tokenizer that is enough to colour the SQL that EF Core logs. */
export function tokenizeSql(sql: string): SqlToken[] {
  const tokens: SqlToken[] = [];
  const push = (kind: SqlTokenKind, text: string) => {
    const last = tokens[tokens.length - 1];
    if (kind === "plain" && last?.kind === "plain") last.text += text;
    else tokens.push({ kind, text });
  };
  for (const match of sql.matchAll(PATTERN)) {
    const [, comment, string, param, number, word, other] = match;
    if (comment !== undefined) push("comment", comment);
    else if (string !== undefined) push("string", string);
    else if (param !== undefined) push("param", param);
    else if (number !== undefined) push("number", number);
    else if (word !== undefined) push(KEYWORDS.has(word.toLowerCase()) ? "keyword" : "ident", word);
    else if (other !== undefined) push("plain", other);
  }
  return tokens;
}
