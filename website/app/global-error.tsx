"use client";

/**
 * Shown only if the page itself fails in the browser (for example a tab left open while a
 * new version of the site was published). One click reloads the latest version.
 */
export default function GlobalError() {
  return (
    <html lang="en">
      <body style={{ margin: 0, fontFamily: "system-ui, sans-serif", color: "#0f1b2d", background: "#ffffff" }}>
        <main style={{ maxWidth: 520, margin: "18vh auto", padding: "0 24px" }}>
          <h1 style={{ fontSize: 26, fontWeight: 600 }}>MessageFlow Media</h1>
          <p style={{ fontSize: 16, lineHeight: 1.6, color: "#3c4a60" }}>
            The page was updated while it was open. Reload to see the latest version.
          </p>
          <button
            type="button"
            onClick={() => window.location.reload()}
            style={{ marginTop: 12, height: 44, padding: "0 20px", border: 0, borderRadius: 10, background: "#2563eb", color: "#fff", fontSize: 15, fontWeight: 600, cursor: "pointer" }}
          >
            Reload
          </button>
        </main>
      </body>
    </html>
  );
}
