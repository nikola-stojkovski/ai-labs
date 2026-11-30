# Phase 3 corpus

Synthetic payroll law and company policies for the Phase 3 labs. The rules, rates and amounts are invented test data, not real law, even where they look realistic. The income tax (10%) and contribution (28%) rates match `SyntheticPayroll` in `Labs.Common`.

## Layout

| Folder | Contents | Documents |
| --- | --- | --- |
| `law/mk` | Law for MK | 14 |
| `law/rs` | Law for RS | 15 |
| `policies/acme`, `policies/globex`, `policies/initech` | Company policies for the three tenants | 19 |

## Front matter

Every document starts with YAML front matter:

| Field | Meaning |
| --- | --- |
| `title` | Document title |
| `country` | `MK` or `RS`; empty for a company policy that applies in every country where the tenant employs people |
| `tenant` | `acme`, `globex` or `initech`; empty for law, which applies to every tenant |
| `type` | `law` or `policy` |
| `effective_from` | First day the document applies |
| `effective_to` | Last day it applies; empty while it is in force |

## Built-in difficulties

- **Versions of the same rule:** minimum wage (MK and RS, 2025 and 2026) and RS working time (overtime 26% in 2025, 30% in 2026). Only the effective dates tell them apart.
- **Same topic, two countries:** most law documents exist for both MK and RS with different numbers.
- **Law vs company policy:** carry-over of leave, sick pay, payment dates, mileage and remote work are set both by law and by tenant policies.
- **Tables:** contributions, sick pay, severance, per diem, holidays, retention.
- **Long sections:** MK overtime and MK and Acme carry-over put the answer deep inside a long section.
- **Answers that depend on the heading:** the MK night work section never says "night" in the sentence with the rate.

## `questions.json`

30 questions with known answer locations, for measuring retrieval.

| Field | Meaning |
| --- | --- |
| `id` | `q01` to `q30` |
| `question` | Written as an employee would ask it |
| `context` | Who is asking: `country`, `tenant` and/or `asOf` date. Used later for metadata filters |
| `expected.file` | Path of the document with the answer, relative to this folder |
| `expected.section` | The `##` heading of the section that holds the answer |
| `answer` | The answer, for checking generated answers in Phase 4 |
| `tags` | Which difficulty the question tests (see above) |

A retrieved chunk counts as a hit when it comes from `expected.file` and contains the text of `expected.section`.
