audience: manager
title: Change the fraud rules
keywords: fraud rules hold score large amount fast transfers threshold limit change tune strict fewer more false alarms history قواعد الاحتيال حد تغيير
link: /admin/rules | Fraud rules
facts: rules
ask: What happens if I lower the hold score?
---
Only a manager can change the fraud rules. Type the new limits and a reason, choose Review rule changes and save. A change of the first three applies from the next transfer, and old transfers keep their score. A change of the two manager limits applies at once, also to transfers already on hold.
- Hold score (0.41 to 1): a transfer with this score or more is held. Lower means more transfers held and more work for agents. Higher means more fraud can pass.
- Large amount: this amount or more adds 0.40 to the score.
- Fast transfers: this many or more in 10 minutes adds 0.20.
- Manager amount: a transfer of this amount or more is always held, also to a known recipient, and only a manager can decide it.
- Manager score (0.41 to 1): only a manager can decide a held transfer with this score or more. Lower means more cases for managers.
Too many false alarms: raise the hold score, the large amount or the number of fast transfers. Too much fraud passes: lower them.
Before you change them, compare the false alarms and the rejected transfers in Reports. The history on the page shows who changed what, and why.
