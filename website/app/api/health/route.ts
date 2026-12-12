import { ping } from "@/lib/supabase";

// Called every 3 days by .github/workflows/keep-supabase-awake.yml so the free
// Supabase project never pauses. One tiny read of zero rows: no writes, no emails,
// no subscriber data in the answer.
export const dynamic = "force-dynamic";

export async function GET() {
  try {
    await ping();
    return Response.json({ ok: true }, { headers: { "Cache-Control": "no-store" } });
  } catch (error) {
    console.error("health:", error);
    return Response.json({ ok: false, error: "database_unavailable" }, { status: 503, headers: { "Cache-Control": "no-store" } });
  }
}
