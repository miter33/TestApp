---
name: resume-pipeline
description: Automated parallel resume adaptation system — generates ATS-optimized .docx + Google Doc per job posting URL, with a companion fix skill for Jobscan feedback iteration
metadata:
  type: project
---

# Resume Pipeline — Design Spec

**Date:** 2026-06-08  
**Author:** Aliaksei Guivan  
**Status:** Approved

---

## Problem

Manually adapting a base resume for each job posting is slow and repetitive. The current workflow (Claude.ai → Jobscan → fix → repeat) works but must be done one position at a time. With many open positions, this doesn't scale.

---

## Goal

Automate the per-position resume adaptation so multiple positions can be processed in parallel, each in its own Claude Code session, with a clean Jobscan feedback loop.

---

## Scope

Two new Claude Code skills:

- **`resume-pipeline`** — takes a job URL, produces a tailored `.docx` and Google Doc in Drive
- **`resume-fix`** — takes pasted Jobscan feedback, applies fixes, overwrites both Drive files

Out of scope: PDF creation (user handles this manually), browser automation, cover letters (future).

---

## Prerequisites

### Existing infrastructure reused

- **Base CV:** Google Doc `14Ttv5Kl4xi8pt2hPQNafgArGrI8G0mPWouUTRi9wpb8` — hardcoded in both skills
- **`resume-builder` skill:** existing skill with full `.docx` generation logic (Node.js + `docx` npm package), ATS keyword placement rules, formatting spec — both new skills invoke this logic
- **Google Drive MCP:** `mcp__claude_ai_Google_Drive__*` tools — already available in this environment

### Node.js + docx package

Required for `.docx` generation (same as `resume-builder`). Install once if not present:
```powershell
npm install -g docx
```

---

## Skill 1: `resume-pipeline`

### Trigger

User invokes the skill in a Claude Code session and provides a job posting URL. Multiple sessions can run simultaneously — one per position.

### Input

```
Job URL: https://www.linkedin.com/jobs/view/...
```

### Workflow

**Step 1 — Scrape the job posting**

Use `WebFetch` on the provided URL to retrieve the job description text. Extract:
- Job title (exact string as written in the posting)
- Company name
- Required skills, technologies, methodologies
- Soft skills / behavioural keywords
- Any "nice to have" skills (treat as lower priority, do not add without basis in base CV)

If `WebFetch` fails (gated page, redirect): report the error clearly and stop. Do not attempt to generate without a job description.

**Step 2 — Read base CV**

Use `mcp__claude_ai_Google_Drive__read_file_content` with file ID `14Ttv5Kl4xi8pt2hPQNafgArGrI8G0mPWouUTRi9wpb8` to get the current base CV content.

**Step 3 — Keyword gap analysis**

Apply the ATS keyword analysis rules from `resume-builder` SKILL.md:

| Keyword type | Action |
|---|---|
| Phrasing mismatch (same skill, different words) | Propose fix in-place |
| Hard skill — confirmed in base CV | Propose adding to Skills section + most relevant bullet |
| Hard skill — NOT in base CV | List as SKIPPED — never propose adding |
| Soft skill (collaboration, ownership, etc.) | Propose weaving into single most natural existing bullet |
| Exact job title | Propose placement in header tagline + summary opening sentence |

**Present all proposals to the user and wait for confirmation before generating.** Format:

```
Proposed changes for [Company] — [Job Title]:

SAFE FIXES (phrasing only):
  1. "Microservices" → "Microservices Architecture" in Skills + 2 bullets
  2. "CI/CD" → "CI/CD Pipelines" in Skills

ADDITIONS (confirmed in your background):
  3. Add "Azure Service Bus" to Skills > Messaging
  4. Weave "cross-functional collaboration" into Godel bullet 3

JOB TITLE:
  5. "Senior .NET Engineer" in header tagline + summary opening

SKIPPED (not in your background — will not be added):
  - Domain-Driven Design — marked as "plus", not confirmed

Shall I proceed with all of these? Or let me know which to skip or adjust.
```

Wait for user reply. Apply only confirmed changes. If user says "yes" or "go ahead", apply all proposed items.

**Step 4 — Generate tailored `.docx`**

Invoke the full `.docx` generation logic from `resume-builder` SKILL.md (Steps 4–5):
- Header: 3-column table (photo · name+tagline · contact)
- Tagline: `[Exact Job Title from JD] · .NET · C# · [Key Stack] · 6+ Years of Experience`
- Section headers: blue bottom border, bold, allCaps
- Bullets: docx numbering config (never unicode)
- Page: A4, tight margins (~0.47 inch), Calibri, one page
- Validate with docx validator before proceeding

File name: `Aliaksei_Guivan_CV_[Company].docx`

**Step 5 — Upload `.docx` to Google Drive**

Use `mcp__claude_ai_Google_Drive__create_file` with `base64_content` (the encoded `.docx` bytes) and `contentMimeType: application/vnd.openxmlformats-officedocument.wordprocessingml.document`. Set `disableConversionToGoogleType: true` so Drive stores it as `.docx`, not a Google Doc.

- If the `Job Applications/` folder does not exist: create it first using `create_file` with `mimeType: application/vnd.google-apps.folder` and no content
- If a file with the same name already exists: append the current date (e.g. `_2026-06-08`) to the title to avoid overwriting

**Step 6 — Create Google Doc in Drive**

The Drive MCP does not convert `.docx` → Google Doc directly. Instead, upload the resume as plain text (`textContent`, `contentMimeType: text/plain`) — Drive auto-converts `text/plain` to a native Google Doc. Use the same `parentId` folder. Title: same base name without `.docx` extension.

The Google Doc will have simplified formatting compared to the `.docx` — it is intended for reviewing and manual edits only. The `.docx` is the authoritative formatted version for Jobscan.

**Step 7 — Return results**

Output to user:
```
✓ Resume generated for [Company] — [Job Title]

.docx:      [Drive link]
Google Doc: [Drive link]

Changes made:
- Added "Azure Service Bus" to Skills > Messaging
- Changed "Microservices" → "Microservices Architecture" in 2 bullets
- Wove "cross-functional collaboration" into Godel bullet 3
- Job title "Senior .NET Engineer" placed in header + summary
```

---

## Skill 2: `resume-fix`

### Trigger

After the user uploads the `.docx` to Jobscan (downloaded → exported as PDF → uploaded), they paste the Jobscan feedback text into the same Claude Code session.

### Input

```
Jobscan feedback:
[pasted text from Jobscan results page]

Files:
.docx: [Drive link from resume-pipeline output]
Google Doc: [Drive link from resume-pipeline output]
```

The skill should also accept the Drive links being already in session context from `resume-pipeline` (user does not need to re-paste them if in the same session).

### Workflow

**Step 1 — Parse Jobscan feedback**

Extract from the pasted text:
- Overall match score (%)
- Missing hard skills / keywords
- Missing soft skills
- Job title match status
- Any other flagged issues (formatting, length, etc.)

**Step 2 — Read current resume**

Download the current `.docx` from Drive using the file link. This is the file that was just scanned — not the base CV.

**Step 3 — Apply fixes**

For each issue from Jobscan, apply the same ATS placement rules as `resume-pipeline` Step 3. Additional rule: if Jobscan flags a skill the user genuinely does not have, skip it and note it in the output — never fabricate.

**Step 4 — Regenerate and overwrite**

Regenerate the full `.docx` with fixes applied. Validate. Overwrite the existing `.docx` in Drive (same file ID, same name — Drive keeps version history).

**Step 5 — Update Google Doc**

Overwrite the Google Doc in Drive with the updated content.

**Step 6 — Report**

```
✓ Fixes applied for [Company]

Issues addressed (X/Y):
- Added "CI/CD" to Skills > Cloud & Infrastructure
- Added "unit testing" to Godel bullet on test practices
- Changed summary job title to match JD exactly

Skipped (not in your background):
- "Domain-Driven Design" — not confirmed, not added

Estimated coverage improvement: 72% → 86%
```

---

## Google Drive Output Structure

```
Job Applications/
  Aliaksei_Guivan_CV_Esurance.docx
  Aliaksei_Guivan_CV_Esurance          ← native Google Doc
  Aliaksei_Guivan_CV_CompanyB.docx
  Aliaksei_Guivan_CV_CompanyB
  ...
```

---

## Per-Position Workflow (end to end)

```
1. Open a new Claude Code session
2. Invoke resume-pipeline with job URL
3. Receive .docx + Google Doc links + changelog  (~2–3 min)
4. Download .docx → export as PDF → upload to Jobscan
5. Copy Jobscan feedback text → paste into same session
6. Invoke resume-fix
7. Re-download updated .docx → re-upload to Jobscan
8. Repeat steps 5–7 until score is satisfactory
```

For multiple positions: open a separate session per position, run steps 1–3 in all sessions simultaneously. Steps 4–8 are sequential per position but independent across positions.

---

## What is NOT automated

| Item | Reason |
|---|---|
| PDF export | User downloads .docx and exports manually |
| Jobscan upload | Requires authenticated browser session |
| Jobscan feedback reading | User copy-pastes (avoids browser automation complexity) |
| Cover letter | Out of scope for this iteration |
| Skill gap confirmation dialog | Skipped for speed; user reviews changelog + Google Doc |

---

## Future Scope

- Orchestrator skill accepting a list of URLs and dispatching one background agent per position (Approach 2 from design session)
- Cover letter generation companion
- Jobscan score tracking in a Google Sheet
