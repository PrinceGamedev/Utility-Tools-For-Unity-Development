# Data rules

For every part of it. *(general)* = good practice, not proven here yet.

- **Ask of every step: what if the app closes right here, and what if it runs twice?** That question finds most of the bugs in this area.
- **One place changes each value.** Everything else asks it. A second way to give the same thing is where it is lost or doubled.
- **Saved first, shown after.** The screen and its animation come behind the saved value, never before it.
- **What a player owns is never in a log, a report or a commit,** and neither are keys and passwords.
