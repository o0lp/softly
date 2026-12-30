#!/bin/sh
# Installs a packed package in a new project, and uses it from TypeScript, and from JavaScript with import and require.
set -eu
package=$(realpath "$1")
folder=$(mktemp -d)
cd "$folder"
npm init -y > /dev/null
npm install --no-audit --no-fund "$package" typescript@7 > /dev/null
cat > use.mts <<'TS'
import { SoftlyError, softScope, verify } from "@o0lp/softly";
const order: { total: number } = { total: 100 };
try {
  softScope(() => verify(order.total).isGreaterThan(1).isEqualTo(108));
  throw new Error("The check passed.");
} catch (error) {
  if (!(error instanceof SoftlyError) || error.failures.length !== 1) throw error;
}
TS
npx tsc --strict --module nodenext --target es2024 --lib es2024,dom use.mts
cp use.mts use.cts
npx tsc --strict --module nodenext --target es2024 --lib es2024,dom use.cts
node use.mjs
node use.cjs
echo "The package works."
