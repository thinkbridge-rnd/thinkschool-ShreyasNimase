USE QuotesDb;
GO

-- Authors 
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Mark Twain', 'classic');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Jane Austen', 'classic');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Oscar Wilde', 'classic');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Aristotle', 'classic');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Maya Angelou', 'modern');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Steve Jobs', 'modern');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Brene Brown', 'modern');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Haruki Murakami', 'modern');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Seneca', 'classic');
INSERT INTO dbo.Authors (Name, Era) VALUES (N'Toni Morrison', 'modern');

-- Quotes 
INSERT INTO dbo.Quotes (AuthorId, Text, CreatedAt) VALUES
(1, N'The secret of getting ahead is getting started.', '2026-01-15'),
(1, N'Kindness is the language which the deaf can hear and the blind can see.', '2026-03-02'),
(1, N'Courage is resistance to fear, mastery of fear, not absence of fear.', '2026-11-20'),
(2, N'There is no charm equal to tenderness of heart.', '2026-02-10'),
(2, N'A large income is the best recipe for happiness I ever heard of.', '2026-06-18'),
(3, N'Be yourself; everyone else is already taken.', '2026-01-28'),
(3, N'We are all in the gutter, but some of us are looking at the stars.', '2026-05-09'),
(3, N'I can resist everything except temptation.', '2026-12-10'),
(4, N'We are what we repeatedly do.', '2026-04-04'),
(4, N'Knowing yourself is the beginning of all wisdom.', '2026-09-14'),
(5, N'Nothing will work unless you do.', '2026-02-22'),
(5, N'Try to be a rainbow in someone''s cloud.', '2026-07-30'),
(5, N'We delight in the beauty of the butterfly, but rarely admit the changes it has gone through.', '2026-12-12'),
(6, N'Stay hungry, stay foolish.', '2026-03-17'),
(6, N'Your time is limited, so do not waste it living someone else''s life.', '2026-10-05'),
(7, N'Courage starts with showing up and letting ourselves be seen.', '2026-08-21'),
(7, N'Vulnerability is not weakness.', '2026-12-13'),
(8, N'Pain is inevitable. Suffering is optional.', '2026-05-27'),
(9, N'We suffer more often in imagination than in reality.', '2026-06-06'),
(9, N'Luck is what happens when preparation meets opportunity.', '2026-11-03');

-- Tags
INSERT INTO dbo.Tags (Name, Category) VALUES (N'wisdom', 'classic');
INSERT INTO dbo.Tags (Name, Category) VALUES (N'humor', 'classic');
INSERT INTO dbo.Tags (Name, Category) VALUES (N'life', 'classic');
INSERT INTO dbo.Tags (Name, Category) VALUES (N'innovation', 'modern');
INSERT INTO dbo.Tags (Name, Category) VALUES (N'courage', 'modern');
INSERT INTO dbo.Tags (Name, Category) VALUES (N'reflection', 'modern');

-- QuoteTags (QuoteId, TagId)
INSERT INTO dbo.QuoteTags (QuoteId, TagId) VALUES
(1, 1), (2, 3), (3, 5), (4, 3), (5, 2), (6, 2), (7, 3), (8, 2), (9, 1),
(10, 1), (11, 6), (12, 5), (13, 3), (14, 4), (15, 3), (16, 5), (17, 6);
