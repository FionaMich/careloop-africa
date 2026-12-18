# Guideline notes: Kenya

Plain-language notes that explain why each loop rule fires in this market. They paraphrase the thresholds in pack.json
and name the source each threshold was taken from; they are not the guideline text itself. The loops service embeds one
passage per heading, stores the vectors in Qdrant, and the loop summary cites the passage that explains a loop as [G1], [G2] and so on.
Synthetic demo material: a clinician must review these notes before any real use.

## Blood pressure above target
A reading at or above 140/90 mmHg is above target for an adult and opens a follow-up loop owned by the nurse. The patient is asked to come back for a repeat reading and review within the facility's follow-up window.
Source: Kenya CVD guidelines 2018; WHO HEARTS

## Severe blood pressure reading
A reading at or above 180/110 mmHg is a red flag. The loop is an emergency owned by the clinician, the patient is contacted the same day, and a reading entered on a phone shows the emergency number at once.
Source: Kenya CVD guidelines 2018; WHO HEARTS

## Impossible blood pressure reading
A systolic value above 300 or below 50 mmHg cannot be a real reading. It opens a data-check loop rather than a clinical one, so a typing error never becomes an emergency.
Source: pack.json data rules

## Blood glucose above target
A glucose of 11.1 mmol/L or more is above target and opens a review loop. Readings at or above 20.0 mmol/L or at or below 3.9 mmol/L are red flags handled as emergencies by the clinician; a value above 60.0 is treated as a data error.
Source: Kenya diabetes guidelines 2018; WHO

## High HIV viral load
A viral load of 1000 copies/mL or more means treatment is not suppressing the virus. The loop is urgent, owned by the nurse: the patient is called back for enhanced adherence counselling and a repeat test within the national window.
Source: Kenya ART Guidelines 2022; WHO 2021

## Missed visit and interruption in treatment
A patient who misses a scheduled visit is traced early, because tracing is easiest in the first days. The loop starts with a discreet message, then a call, then a task to the Community health promoter (CHP); it closes only with evidence of a visit or a documented outcome.
Source: Kenya ART Guidelines 2022; WHO 2021

## Missed refill
A refill not collected by its due date opens a loop before the patient runs out of medicine. The patient is reminded discreetly, offered another day, and the Community health promoter (CHP) is asked to follow up if there is no reply.
Source: Kenya ART Guidelines 2022; WHO 2021

## Community referral not completed
A referral from the Community health promoter (CHP) to the facility stays open until the facility records the visit. If the patient has not arrived by the deadline the loop escalates back to the Community health promoter (CHP), who confirms whether the patient was seen elsewhere, declined, or still needs help.
Source: Community Health Toolkit referral flow; pack.json timers
