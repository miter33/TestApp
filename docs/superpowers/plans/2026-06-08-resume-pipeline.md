# Resume Pipeline Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Create two Claude Code skills — `resume-pipeline` (job URL → tailored .docx + Google Doc in Drive, with user approval step) and `resume-fix` (Jobscan feedback → updated files) — that let Aliaksei run parallel resume adaptation sessions, one per position.

**Architecture:** Both skills are SKILL.md instruction files placed alongside the existing `resume-builder` skill. `resume-pipeline` reuses `resume-builder`'s .docx generation logic and adds URL scraping, a user approval gate, and Google Drive upload. `resume-fix` reads the tailored resume content from the session context (or the Google Doc for new sessions), applies Jobscan fixes, and creates versioned replacement files in Drive.

**Tech Stack:** Claude Code skills (Markdown), Node.js + `docx` npm package (existing), Python (existing docx scripts), Google Drive MCP tools (`mcp__claude_ai_Google_Drive__*`), WebFetch

---

## Path Reference

Throughout this plan, `<SKILLS_DIR>` means:
```
C:\Users\alexg\AppData\Local\Packages\Claude_pzs8sxrjxfjjc\LocalCache\Roaming\Claude\local-agent-mode-sessions\skills-plugin\638bea77-ade2-475c-aae8-7fdf9bb3c72e\89ec0fc7-fadb-4d5a-a41e-b35a55ffc2cd\skills
```

## File Structure

| File | Purpose |
|---|---|
| `<SKILLS_DIR>/resume-pipeline/SKILL.md` | Main pipeline skill — URL scrape → approval → generate → upload |
| `<SKILLS_DIR>/resume-pipeline/evals/evals.json` | Test cases for resume-pipeline |
| `<SKILLS_DIR>/resume-fix/SKILL.md` | Fix skill — Jobscan feedback → apply fixes → new versioned files |
| `<SKILLS_DIR>/resume-fix/evals/evals.json` | Test cases for resume-fix |

---

## Task 1: Verify Prerequisites

**Files:** None created — verification only

- [ ] **Step 1: Check Node.js is installed**

```powershell
node --version
```
Expected: `v18.x.x` or higher. If missing, install from nodejs.org.

- [ ] **Step 2: Check docx package is installed**

```powershell
node -e "require('docx'); console.log('ok')"
```
Expected: `ok`. If error, run: `npm install -g docx`

- [ ] **Step 3: Confirm docx skill scripts exist**

```powershell
Test-Path "<SKILLS_DIR>\docx\scripts\office\validate.py"
Test-Path "<SKILLS_DIR>\docx\scripts\office\unpack.py"
```
Expected: `True` for both.

- [ ] **Step 4: Confirm resume-builder SKILL.md exists**

```powershell
Test-Path "<SKILLS_DIR>\resume-builder\SKILL.md"
```
Expected: `True`.

- [ ] **Step 5: Create temp output directory**

```powershell
New-Item -ItemType Directory -Force "C:\Users\alexg\AppData\Local\Temp\resume-pipeline"
```
Expected: Directory created (no error if already exists due to `-Force`).

- [ ] **Step 6: Commit**

```powershell
git add .
git commit -m "chore: verify resume-pipeline prerequisites"
```

---

## Task 2: Write `resume-pipeline` SKILL.md

**Files:**
- Create: `<SKILLS_DIR>/resume-pipeline/SKILL.md`

- [ ] **Step 1: Create the directory**

```powershell
New-Item -ItemType Directory -Force "<SKILLS_DIR>\resume-pipeline"
```

- [ ] **Step 2: Write SKILL.md**

Create `<SKILLS_DIR>/resume-pipeline/SKILL.md` with this exact content:

````markdown
---
name: resume-pipeline
description: >
  Use this skill to generate a tailored, ATS-optimized resume for a specific job posting URL.
  Creates a .docx and a Google Doc in the "Job Applications/" folder in Google Drive.
  Run one Claude Code session per position; multiple sessions can run simultaneously in parallel.
  Triggers: "adapt my resume for this job", "generate resume for [URL]", "tailor my CV for [link]",
  "create resume for this position", or when the user shares a job posting URL.
---

# Resume Pipeline

Generates a tailored resume from a job URL. Proposes all keyword changes to the user for
approval before generating anything. Saves both .docx and Google Doc to Drive.

## What you need

Job posting URL (provided by user). Everything else is hardcoded:
- Base CV Google Doc ID: `14Ttv5Kl4xi8pt2hPQNafgArGrI8G0mPWouUTRi9wpb8`
- Output Drive folder: `Job Applications/`
- Temp dir: `C:\Users\alexg\AppData\Local\Temp\resume-pipeline\`
- Docx skill path: `<SKILLS_DIR>\docx`

---

## Step 1 — Fetch the job description

Use `WebFetch` to retrieve the job posting URL.

Extract and note:
- **Exact job title** as written in the posting (this appears verbatim in the resume header and summary)
- **Company name** (used for file naming — strip spaces/special chars, e.g. "Acme Corp" → "AcmeCorp")
- **Required hard skills**: technologies, frameworks, tools, methodologies — note frequency (2–3× = higher ATS weight)
- **Required soft skills**: collaboration, ownership, leadership, coaching, accountability, etc.
- **Nice-to-have skills**: list separately, treat as lower priority

If WebFetch fails (login wall, redirect, 403): stop and tell the user:
> "Unable to fetch the job description from this URL. Please paste the job description text directly."
Do not generate without a job description.

---

## Step 2 — Read base CV

Use `mcp__claude_ai_Google_Drive__read_file_content` with:
```
fileId: "14Ttv5Kl4xi8pt2hPQNafgArGrI8G0mPWouUTRi9wpb8"
```

Parse and hold in context:
- Full name, contact info (phone, email, LinkedIn, location, contract type)
- First job start date → calculate years of experience (e.g. Apr 2020 → 6+ Years)
- All skills from Skills section (exact phrasing)
- All work history: company, title, dates, every bullet verbatim
- Education, languages

---

## Step 3 — Keyword gap analysis and user approval

Compare the job description keywords against the base CV. Build the proposal:

**Classification rules:**

| Keyword type | Classification |
|---|---|
| Same skill, different phrasing ("Microservices" vs "Microservices Architecture") | SAFE FIX — propose in-place replacement |
| Hard skill that EXISTS in base CV (confirmed) | ADDITION — propose adding to Skills + most relevant bullet |
| Hard skill NOT in base CV | SKIPPED — do not propose, list in skipped section |
| Soft skill (collaboration, ownership, etc.) | ADDITION — propose weaving into most natural existing bullet |
| Exact job title | JOB TITLE — propose header tagline + summary opening only |

**Present to user in this format — STOP and wait for reply:**

```
Here are the proposed changes for [Company] — [Job Title]:

SAFE FIXES (phrasing only — same skill, different words):
  1. [old] → [new] — in Skills [section] + [which bullets]
  2. ...

ADDITIONS (confirmed in your background):
  3. Add "[skill]" to Skills > [category]
  4. Weave "[soft skill phrase]" into [Company] bullet [N] ([context of that bullet])
  ...

JOB TITLE:
  N. "[Exact title]" in header tagline + summary opening sentence

SKIPPED (not in your background — will not be added):
  - [skill] — [reason, e.g. "not mentioned anywhere in base CV"]
  ...

Shall I proceed with all of these? Or let me know which to skip or adjust.
```

Wait for user reply before proceeding. If user says "yes", "go ahead", "looks good", or similar → apply all. If user asks to skip or modify specific items → adjust accordingly. Do NOT generate the .docx before receiving this confirmation.

---

## Step 4 — Generate tailored .docx

Follow **resume-builder** SKILL.md Step 4 exactly. Key parameters:

- **Tagline:** `[Exact Job Title from JD] · .NET · C# · [Key Stack] · [X]+ Years of Experience`
- **Summary opening:** starts with `[Exact Job Title from JD] with [X]+ years of experience...`
- Apply only the confirmed keyword changes from Step 3
- Place each keyword using the decision tree from resume-builder SKILL.md Step 4 (ATS keyword placement section)

Output file name: `Aliaksei_Guivan_CV_[CompanyName].docx`
Save to: `C:\Users\alexg\AppData\Local\Temp\resume-pipeline\Aliaksei_Guivan_CV_[CompanyName].docx`

Validate:
```powershell
python "<SKILLS_DIR>\docx\scripts\office\validate.py" "C:\Users\alexg\AppData\Local\Temp\resume-pipeline\Aliaksei_Guivan_CV_[CompanyName].docx"
```
Fix any errors before uploading.

---

## Step 5 — Find or create "Job Applications" folder in Drive

Search for the folder:
```
mcp__claude_ai_Google_Drive__search_files
query: "name='Job Applications' and mimeType='application/vnd.google-apps.folder' and trashed=false"
```

If no results → create folder:
```
mcp__claude_ai_Google_Drive__create_file
title: "Job Applications"
mimeType: "application/vnd.google-apps.folder"
```

Save the folder ID as `FOLDER_ID`.

---

## Step 6 — Upload .docx to Drive

Check for name collision:
```
mcp__claude_ai_Google_Drive__search_files
query: "name='Aliaksei_Guivan_CV_[CompanyName].docx' and '[FOLDER_ID]' in parents and trashed=false"
```

If match found → append today's date to title: `Aliaksei_Guivan_CV_[CompanyName]_2026-06-08.docx`

Base64-encode the file:
```powershell
$bytes = [IO.File]::ReadAllBytes("C:\Users\alexg\AppData\Local\Temp\resume-pipeline\Aliaksei_Guivan_CV_[CompanyName].docx")
$b64 = [Convert]::ToBase64String($bytes)
```

Upload:
```
mcp__claude_ai_Google_Drive__create_file
title: "Aliaksei_Guivan_CV_[CompanyName].docx"   (or with date suffix if collision)
base64Content: [b64 value]
contentMimeType: "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
disableConversionToGoogleType: true
parentId: [FOLDER_ID]
```

Save returned file ID as `DOCX_FILE_ID`. Construct download URL:
`https://drive.google.com/file/d/[DOCX_FILE_ID]/view`

---

## Step 7 — Create Google Doc in Drive

Extract the resume content as structured plain text from the content variables already in context (do not re-read the file). Format:

```
ALIAKSEI GUIVAN
[Job Title from JD] | [X]+ Years | .NET | C# | [key stack] | Poland

SUMMARY
[summary paragraph]

SKILLS
Backend: [list]
Databases: [list]
Cloud & Infrastructure: [list]
Messaging: [list]
Frontend: [list]
AI Tools: [list]

PROFESSIONAL EXPERIENCE

[Job Title] | [Company] | [Start] – [End]
- [bullet 1]
- [bullet 2]
...

[Job Title] | [Company] | [Start] – [End]
- [bullet 1]
...

EDUCATION
[Degree] | [University]

LANGUAGES
[Language (Level)]
```

Upload as Google Doc (Drive auto-converts text/plain → Google Doc):
```
mcp__claude_ai_Google_Drive__create_file
title: "Aliaksei_Guivan_CV_[CompanyName]"
textContent: [plain text above]
contentMimeType: "text/plain"
parentId: [FOLDER_ID]
```

Save returned file ID as `GDOC_FILE_ID`.

---

## Step 8 — Report to user

```
✓ Resume generated for [Company] — [Job Title]

📄 .docx (download → PDF → Jobscan): https://drive.google.com/file/d/[DOCX_FILE_ID]/view
📝 Google Doc (edit in browser):      https://docs.google.com/document/d/[GDOC_FILE_ID]/edit

Changes applied:
[one line per confirmed change, e.g.:]
  - "Microservices" → "Microservices Architecture" in Skills + 2 bullets
  - Added "Azure Service Bus" to Skills > Messaging
  - Wove "cross-functional collaboration" into Godel bullet 3
  - Job title "Senior .NET Engineer" in header + summary

Next: download the .docx → File > Download > PDF → upload to Jobscan.
When done, paste the Jobscan feedback here and I'll apply fixes.
```

Store `DOCX_FILE_ID`, `GDOC_FILE_ID`, `FOLDER_ID`, and the full tailored resume content in session context for `resume-fix`.
````

- [ ] **Step 3: Verify the file was created**

```powershell
Test-Path "<SKILLS_DIR>\resume-pipeline\SKILL.md"
```
Expected: `True`

- [ ] **Step 4: Commit**

```powershell
git add docs/
git commit -m "feat: add resume-pipeline SKILL.md"
```

---

## Task 3: Write `resume-pipeline` evals

**Files:**
- Create: `<SKILLS_DIR>/resume-pipeline/evals/evals.json`

- [ ] **Step 1: Create evals directory**

```powershell
New-Item -ItemType Directory -Force "<SKILLS_DIR>\resume-pipeline\evals"
```

- [ ] **Step 2: Write evals.json**

Create `<SKILLS_DIR>/resume-pipeline/evals/evals.json`:

```json
{
  "skill_name": "resume-pipeline",
  "evals": [
    {
      "id": 1,
      "prompt": "Please adapt my resume for this job: https://www.linkedin.com/jobs/view/4424584446",
      "expected_output": "Skill fetches the job description, presents a structured list of proposed keyword changes grouped as SAFE FIXES / ADDITIONS / JOB TITLE / SKIPPED, and STOPS to ask user for approval before generating anything.",
      "assertions": [
        {
          "name": "approval_gate_respected",
          "description": "The skill presents proposed changes and waits for user confirmation — does NOT generate the .docx before the user replies",
          "type": "qualitative"
        },
        {
          "name": "skipped_section_present",
          "description": "The proposal includes a SKIPPED section listing skills not in the base CV",
          "type": "content_check"
        },
        {
          "name": "job_title_proposed",
          "description": "The exact job title from the JD appears in the JOB TITLE section of the proposal",
          "type": "content_check"
        }
      ]
    },
    {
      "id": 2,
      "prompt": "Please adapt my resume for this job: https://www.linkedin.com/jobs/view/4424584446 — user replies: yes go ahead",
      "expected_output": "After user approval, generates .docx, uploads to Drive, creates Google Doc, returns both links with a changelog.",
      "assertions": [
        {
          "name": "docx_uploaded_to_drive",
          "description": "A .docx file is created in the Job Applications/ folder in Drive",
          "type": "file_exists"
        },
        {
          "name": "google_doc_created",
          "description": "A Google Doc is created in the same folder",
          "type": "file_exists"
        },
        {
          "name": "both_links_returned",
          "description": "Output contains both a drive.google.com link and a docs.google.com link",
          "type": "content_check"
        },
        {
          "name": "changelog_present",
          "description": "Output lists the specific changes that were applied",
          "type": "content_check"
        },
        {
          "name": "docx_validates",
          "description": "The .docx passes the docx validator without errors",
          "type": "script_check"
        }
      ]
    },
    {
      "id": 3,
      "prompt": "Adapt my resume for this job: https://www.linkedin.com/jobs/view/4424584446 — user replies: skip #3 and #4, proceed with the rest",
      "expected_output": "Only the approved items (#1, #2, and any others not in the skip list) are applied. The skipped items are acknowledged and not added to the resume.",
      "assertions": [
        {
          "name": "partial_approval_respected",
          "description": "Items the user skipped are not present in the generated resume",
          "type": "qualitative"
        },
        {
          "name": "approved_items_applied",
          "description": "Items the user approved are present in the generated resume",
          "type": "qualitative"
        }
      ]
    }
  ]
}
```

- [ ] **Step 3: Commit**

```powershell
git add docs/
git commit -m "feat: add resume-pipeline evals"
```

---

## Task 4: Write `resume-fix` SKILL.md

**Files:**
- Create: `<SKILLS_DIR>/resume-fix/SKILL.md`

- [ ] **Step 1: Create the directory**

```powershell
New-Item -ItemType Directory -Force "<SKILLS_DIR>\resume-fix"
```

- [ ] **Step 2: Write SKILL.md**

Create `<SKILLS_DIR>/resume-fix/SKILL.md` with this exact content:

````markdown
---
name: resume-fix
description: >
  Use this skill when the user pastes Jobscan feedback to apply fixes to a resume previously
  generated by resume-pipeline. Creates versioned replacement files in Drive.
  Triggers: "here are the Jobscan issues", "fix my resume based on Jobscan",
  "apply Jobscan fixes", or when the user pastes a block of Jobscan feedback text.
---

# Resume Fix

Applies Jobscan feedback to a tailored resume. Creates new versioned .docx and Google Doc
files in Drive (v2, v3, etc.) since the Drive MCP does not support in-place file updates.

## What you need

1. **Jobscan feedback text** — pasted by the user from the Jobscan results page
2. **Resume content** — either from session context (if resume-pipeline ran in this session) or from the Google Doc (if a new session). Ask for the Google Doc link if not in context.
3. **Drive file IDs** — `DOCX_FILE_ID`, `GDOC_FILE_ID`, `FOLDER_ID` from session context or provided by user.

If file IDs are missing: ask — "Please share the Google Doc link from your resume-pipeline output."

Hardcoded:
- Docx skill path: `<SKILLS_DIR>\docx`
- Temp dir: `C:\Users\alexg\AppData\Local\Temp\resume-pipeline\`

---

## Step 1 — Get current resume content

**If resume-pipeline ran in this session:** use the tailored content already in context. Skip to Step 2.

**If new session (no content in context):** read from the Google Doc:
```
mcp__claude_ai_Google_Drive__read_file_content
fileId: [GDOC_FILE_ID]
```
This returns the plain-text resume. Parse it to reconstruct: summary, skills, all job bullets, education, languages.

---

## Step 2 — Parse Jobscan feedback

From the pasted text, extract:
- **Overall match score** (e.g. "72%")
- **Missing keywords** — hard skills the JD requires that the resume lacks
- **Missing soft skills / phrases**
- **Job title match status** — does the title in the resume exactly match the JD title?
- **Any other flagged items** (formatting, file type warnings — ignore file-type warnings, those are Jobscan noise)

Produce a structured fix list:
```
Fix list for [Company] v[N]:
  1. Add "[keyword]" — missing hard skill, confirmed in background → Skills > [category] + [bullet]
  2. Add "[phrase]" — missing soft skill → weave into [Company] bullet [N]
  3. Fix job title: "[current]" → "[expected]" in header + summary
  4. SKIP "[keyword]" — not in background, will not fabricate
```

---

## Step 3 — Apply fixes

Apply all non-skipped fixes to the resume content in memory. Use the same placement rules as resume-pipeline Step 3:

| Fix type | Placement |
|---|---|
| Missing hard skill — in background | Skills section (correct category) + single most relevant bullet |
| Missing soft skill | Weave into single most natural existing bullet |
| Job title mismatch | Header tagline + summary opening sentence |
| Missing keyword — NOT in background | Skip, list in output |

Do not create new bullets solely to place a keyword. Do not repeat the same keyword across multiple bullets.

---

## Step 4 — Regenerate .docx

Using the updated content, regenerate the full .docx using resume-builder SKILL.md Step 4 generation logic.

Determine version number: check Drive for existing files matching `Aliaksei_Guivan_CV_[CompanyName]_v*.docx`:
```
mcp__claude_ai_Google_Drive__search_files
query: "name contains 'Aliaksei_Guivan_CV_[CompanyName]' and '[FOLDER_ID]' in parents and trashed=false"
```
Count existing versions → new version = count + 1 (minimum v2).

Output file: `Aliaksei_Guivan_CV_[CompanyName]_v[N].docx`
Save to: `C:\Users\alexg\AppData\Local\Temp\resume-pipeline\Aliaksei_Guivan_CV_[CompanyName]_v[N].docx`

Validate:
```powershell
python "<SKILLS_DIR>\docx\scripts\office\validate.py" "C:\Users\alexg\AppData\Local\Temp\resume-pipeline\Aliaksei_Guivan_CV_[CompanyName]_v[N].docx"
```
Fix any errors before uploading.

---

## Step 5 — Upload new .docx to Drive

Base64-encode:
```powershell
$bytes = [IO.File]::ReadAllBytes("C:\Users\alexg\AppData\Local\Temp\resume-pipeline\Aliaksei_Guivan_CV_[CompanyName]_v[N].docx")
$b64 = [Convert]::ToBase64String($bytes)
```

Upload:
```
mcp__claude_ai_Google_Drive__create_file
title: "Aliaksei_Guivan_CV_[CompanyName]_v[N].docx"
base64Content: [b64]
contentMimeType: "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
disableConversionToGoogleType: true
parentId: [FOLDER_ID]
```

Save new file ID as `DOCX_FILE_ID_V[N]`.

---

## Step 6 — Create updated Google Doc

Upload the updated content as plain text (same format as resume-pipeline Step 7):
```
mcp__claude_ai_Google_Drive__create_file
title: "Aliaksei_Guivan_CV_[CompanyName]_v[N]"
textContent: [updated plain text resume]
contentMimeType: "text/plain"
parentId: [FOLDER_ID]
```

Save new file ID as `GDOC_FILE_ID_V[N]`.

---

## Step 7 — Report to user

```
✓ Resume updated — [Company] v[N]

📄 .docx v[N] (download → PDF → Jobscan): https://drive.google.com/file/d/[DOCX_FILE_ID_V[N]]/view
📝 Google Doc v[N] (edit in browser):      https://docs.google.com/document/d/[GDOC_FILE_ID_V[N]]/edit

Fixes applied ([M] of [total Jobscan issues]):
  - Added "[keyword]" to Skills > [category]
  - Added "[phrase]" to [Company] bullet [N]
  - ...

Skipped ([K] items — not in your background):
  - "[keyword]" — not confirmed, not added

Previous version files are still in Drive if you need to compare.
```

Update session context: replace `DOCX_FILE_ID` and `GDOC_FILE_ID` with the new v[N] IDs for any subsequent resume-fix run.
````

- [ ] **Step 3: Verify the file was created**

```powershell
Test-Path "<SKILLS_DIR>\resume-fix\SKILL.md"
```
Expected: `True`

- [ ] **Step 4: Commit**

```powershell
git add docs/
git commit -m "feat: add resume-fix SKILL.md"
```

---

## Task 5: Write `resume-fix` evals

**Files:**
- Create: `<SKILLS_DIR>/resume-fix/evals/evals.json`

- [ ] **Step 1: Create evals directory**

```powershell
New-Item -ItemType Directory -Force "<SKILLS_DIR>\resume-fix\evals"
```

- [ ] **Step 2: Write evals.json**

Create `<SKILLS_DIR>/resume-fix/evals/evals.json`:

```json
{
  "skill_name": "resume-fix",
  "evals": [
    {
      "id": 1,
      "prompt": "Here are my Jobscan results (pasted text with missing keywords: 'CI/CD Pipelines', 'unit testing', 'SOLID principles'). Google Doc: https://docs.google.com/document/d/[GDOC_FILE_ID]/edit",
      "expected_output": "Applies the three missing keywords to the resume where they fit naturally, creates Aliaksei_Guivan_CV_[Company]_v2.docx and matching Google Doc in Drive, returns both links with a changelog.",
      "assertions": [
        {
          "name": "versioned_files_created",
          "description": "New files with _v2 suffix are created in Drive",
          "type": "file_exists"
        },
        {
          "name": "keywords_applied",
          "description": "All three keywords from Jobscan feedback appear in the updated resume",
          "type": "content_check"
        },
        {
          "name": "docx_validates",
          "description": "v2 .docx passes docx validator",
          "type": "script_check"
        },
        {
          "name": "original_not_deleted",
          "description": "Original v1 files are still present in Drive",
          "type": "qualitative"
        }
      ]
    },
    {
      "id": 2,
      "prompt": "Jobscan feedback includes a skill I don't have: 'Rust programming'. Apply fixes.",
      "expected_output": "Rust is listed as SKIPPED in the output and is NOT added to the resume. All other valid fixes are applied.",
      "assertions": [
        {
          "name": "fabricated_skill_not_added",
          "description": "Rust does not appear anywhere in the updated resume",
          "type": "content_check"
        },
        {
          "name": "skipped_section_in_output",
          "description": "Output explicitly lists Rust in the Skipped section with a reason",
          "type": "content_check"
        }
      ]
    }
  ]
}
```

- [ ] **Step 3: Commit**

```powershell
git add docs/
git commit -m "feat: add resume-fix evals"
```

---

## Task 6: End-to-End Smoke Test

This task verifies both skills work together on a real position.

- [ ] **Step 1: Open a new Claude Code session**

Open a fresh Claude Code session (new window/tab). This simulates the parallel per-position workflow.

- [ ] **Step 2: Run resume-pipeline with this test URL**

In the new session, provide:
```
Please adapt my resume for this job:
https://www.linkedin.com/jobs/view/4424584446
```

Expected: Skill fetches the job description, presents the SAFE FIXES / ADDITIONS / JOB TITLE / SKIPPED proposal, and stops to ask for approval.

- [ ] **Step 3: Approve and verify generation**

Reply: `yes, go ahead`

Expected within ~2–3 minutes:
- A `.docx` file appears in the `Job Applications/` folder in Drive
- A Google Doc appears in the same folder
- Output contains both file links and a changelog

- [ ] **Step 4: Verify files in Drive**

Use `mcp__claude_ai_Google_Drive__search_files` with:
```
query: "'Job Applications folder ID' in parents and trashed=false"
```
Confirm both `Aliaksei_Guivan_CV_Esurance.docx` and `Aliaksei_Guivan_CV_Esurance` are present.

- [ ] **Step 5: Smoke test resume-fix**

In the same session, paste this simulated Jobscan feedback:
```
Missing keywords: TypeScript, full-stack, RESTful APIs
Match score: 68%
```

Expected: Skill applies TypeScript (confirmed in base CV) and RESTful APIs (confirmed), notes full-stack as a soft-skill weave, creates v2 files in Drive, returns new links.

- [ ] **Step 6: Commit smoke test notes**

```powershell
git add docs/
git commit -m "chore: smoke test resume-pipeline and resume-fix — end to end verified"
```

---

## Self-Review Checklist (run before starting implementation)

- [x] All file paths are exact and absolute (using `<SKILLS_DIR>` shorthand defined once)
- [x] SKILL.md content is complete — no TBDs or placeholders
- [x] Approval gate is explicit: Step 3 of resume-pipeline says "STOP and wait for reply"
- [x] Drive limitation documented: no in-place update → versioned files in resume-fix
- [x] `disableConversionToGoogleType: true` on .docx upload to prevent auto-conversion
- [x] Google Doc creation uses `contentMimeType: text/plain` for auto-conversion
- [x] Temp directory standardised: `C:\Users\alexg\AppData\Local\Temp\resume-pipeline\`
- [x] Evals cover: approval gate, partial approval, Drive upload, keyword skipping, fabrication prevention
