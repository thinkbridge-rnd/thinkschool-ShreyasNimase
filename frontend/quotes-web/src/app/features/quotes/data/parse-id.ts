// The API's ids are a C# int.
const MAX_ID = 2_147_483_647;

export function parseId(raw: string): number | null {
  if (!/^[1-9]\d*$/.test(raw)) {
    return null;
  }
  const id = Number(raw);
  return id <= MAX_ID ? id : null;
}
