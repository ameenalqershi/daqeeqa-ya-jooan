# Agent operating contract
Trello: https://trello.com/b/Gp552FOw — source of status. Figma: https://www.figma.com/design/YtFZP1HHIKaxZuPy6WxqNJ — design reference.
Start from updated main; reserve task in Active, record dependencies and owner, use feature/<task-id>, small PR with CI evidence. Do not claim completion without tests and independent review.
Backend owns backend/, contracts/, infra/, tests/backend/ and backend CI. Backend must not create or alter UI code, layouts or assets in apps/ or design/.
Customer agent owns apps/customer/; Courier agent owns apps/courier/; Admin agent owns apps/admin/. Shared packages/design_system/ and packages/api_client/ require coordinated ownership; generated client changes originate from reviewed OpenAPI changes. UI cannot modify backend business logic/contracts.
QA owns acceptance and tests/visual/; DevOps coordinates infra/ changes with Backend.
No direct status mutation, local authoritative prices, duplicated cash collection or assignment. Use server-authoritative allowed actions, optimistic concurrency, persistent idempotency, authorization and immutable cash ledger.
No secrets, production data, signing keys, GPS history or personal data in git. Synthetic fixtures only. No production release or license change without owner approval.
