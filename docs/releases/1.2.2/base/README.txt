The four campaign files of MNO 1.2 that campaign-edits.json turns into the
published 1.2.2 ones (rebuild.py checks each against its recipe's base hash).

They were read from integration/dist/SEST_Integration while that folder still
held the 1.2 world. The update after 1.2.3 changes GCO and removes its two
regional cuts there, so the copies the 1.2.2 record needs are kept here,
byte for byte as at feature/mno-r16 df53acd6.
