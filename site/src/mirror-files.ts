/** Other people's programs that are kept here unchanged. tools/mirror.mjs puts the files in R2 and refuses any that don't match. */
export interface MirrorFile { name: string; from: string; sha256: string; size: number; type: string }
export const DS4 = "https://github.com/schmaldeo/DS4Windows";
export const MIRROR: MirrorFile[] = [
  { name: "DS4Windows_3.9.9_x64.zip", from: `${DS4}/releases/download/v3.9.9/DS4Windows_3.9.9_x64.zip`, sha256: "70c4fe79ef63c039e603e298f73dc41a971a9884348288c8a7eb9dc739c4cb9f", size: 4248352, type: "application/zip" },
  { name: "DS4Windows_3.9.9_source.zip", from: `${DS4}/archive/refs/tags/v3.9.9.zip`, sha256: "25ca7b1353a5e81afd9989b359e6b99cdadafb2afed67d265d0641c05ec8e14c", size: 3694983, type: "application/zip" },
  { name: "COPYING.txt", from: "https://raw.githubusercontent.com/schmaldeo/DS4Windows/v3.9.9/COPYING", sha256: "3972dc9744f6499f0f9b2dbf76696f2ae7ad8af9b23dde66d6af86c9dfb36986", size: 35149, type: "text/plain; charset=utf-8" },
];
