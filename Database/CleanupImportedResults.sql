-- Removes the rows created by importing SampleResults.csv.
-- Imported rows are dated 2025; the original sample results are dated now.
USE EduQuizDB;
GO
DELETE FROM dbo.Results WHERE TakenAt < '2026-01-01';
SELECT COUNT(*) AS ResultsLeft FROM dbo.Results;
GO
