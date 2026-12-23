// What a built file must look like before publish.mjs puts it on the site. Tests use small stand-ins with the right names, and those must never get out.
/** Throws when a file can't be the real thing. marker: the text that the app recognises the mod's own files by. */
export function real(name, data, marker) {
  const no = (why) => { throw new Error(`${name} ${why}. Build it again before publishing.`); };
  if (data.length === 0) no("is empty");
  if (/\.(dll|exe)$/i.test(name)) {
    if (data.length < 50000) no(`is only ${data.length} bytes, so it's a stand-in or a broken build`);
    const pe = data.readUInt32LE(60); if (data.toString("latin1", 0, 2) !== "MZ" || pe + 4 > data.length || data.toString("latin1", pe, pe + 4) !== "PE\0\0") no("isn't a Windows program");
  }
  if (marker && !data.includes(Buffer.from(marker, "latin1"))) no(`doesn't have "${marker}" in it, so the app wouldn't recognise it`);
  return data;
}
