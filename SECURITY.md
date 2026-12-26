# Security

Stellwerk changes system settings with administrator rights, so mistakes in it matter.

**Please report problems privately**, not in a public issue: open the **Security** tab of this repository and choose
**Report a vulnerability**. Say what an attacker needs, what they gain, and how to repeat it. This is a hobby project of one person, so
there is no fixed time for an answer. Only the latest version gets fixes.

## What it promises

- The window has no administrator rights, and refuses to open with them. Changes that need them run in a separate process, for one plan
  that you approved.
- That process trusts neither the plan nor the undo records, because any of your programs can write them. It refuses drivers, services
  Windows needs and what those depend on. It changes services from its list, and sets those of other vendors to manual and back. It sets
  registry values only as they are in its list. Undo only touches the same ones, and only sets policies to numbers. A backup of
  noid-privacy is only restored for the user and the run it belongs to. Nothing of another user of the PC is changed.
- History names what undo would really change, whatever an undo record calls itself.
- Other users of the PC can neither read nor write your undo records, nor open the result of an approved change. That result is deleted
  with the first approved change that is made more than a day later.
- The task that runs as SYSTEM can be started by any user of the PC. It only stops services from the list, and only when nothing uses them,
  they do no work and Windows can start them again. It does not say whose program uses one.
- Scripts that run with administrator rights are kept in `C:\Program Files`, where normal programs cannot change them. The only ones are those of
  one noid-privacy release, whose SHA-256 is written down in the source. Their temporary files are in a folder that only administrators
  can open. No environment variable of yours can make the part with administrator rights load a file or change what it does. At most, it
  does not start.
- Files on other PCs are never opened with administrator rights, and never just because another user's program lies there.

## What it does not protect against

- A program that already runs with administrator rights.
- A hostile program that already runs under your own account. Windows does not treat its approval prompt as a wall against that, unless
  Administrator protection is on. Stellwerk makes it harder and does not hand out more than the lists allow, but do not rely on it.
- Environment variables that make .NET load a foreign file, in versions up to 0.2. There, .NET reads them before Stellwerk can do anything
  about it. Since 0.3, Stellwerk is a native program that ignores all of those but one, and the part with administrator rights empties its
  variables before that one counts. Stellwerk also does not ask for administrator rights while it finds such a variable.
