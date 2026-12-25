# Security

Stellwerk changes system settings with administrator rights, so mistakes in it matter.

**Please report problems privately**, not in a public issue: open the **Security** tab of this repository and choose
**Report a vulnerability**. Say what an attacker needs, what they gain, and how to repeat it. This is a hobby project of one person, so
there is no fixed time for an answer. Only the latest version gets fixes.

## What it promises

- The window has no administrator rights. Changes that need them run in a separate process, for one plan that you approved.
- That process trusts neither the plan nor the undo records, because any of your programs can write them. It refuses drivers and services
  Windows needs, only disables services from its list, and only writes registry values whose names are on its list.
- Other users of the PC can neither read nor write your undo records. They can read the result of an approved change, which stays in
  `C:\Program Files\Stellwerk\answers` for about a day.
- The task that runs as SYSTEM can be started by any user of the PC. It only stops services from the list, and only when nothing uses them.
- Scripts that run with administrator rights are kept in `C:\Program Files`, where normal programs cannot change them. The only ones are those of
  one noid-privacy release, whose SHA-256 is written down in the source.

## What it does not protect against

- A program that already runs with administrator rights.
- A hostile program that already runs under your own account. Windows does not treat its approval prompt as a wall against that, unless
  Administrator protection is on. Stellwerk makes it harder and does not hand out more than the lists allow, but do not rely on it.
