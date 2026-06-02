USE [master]
GO
/****** Object:  Database [NSDLProteanSG]    Script Date: 20-05-2026 13:05:13 ******/
CREATE DATABASE [NSDLProteanSG]
 CONTAINMENT = NONE
 ON  PRIMARY 
( NAME = N'NSDLProteanSG', FILENAME = N'C:\Program Files\Microsoft SQL Server\MSSQL17.SQLEXPRESS\MSSQL\DATA\NSDLProteanSG.mdf' , SIZE = 6609536KB , MAXSIZE = UNLIMITED, FILEGROWTH = 65536KB )
 LOG ON 
( NAME = N'NSDLProteanSG_log', FILENAME = N'C:\Program Files\Microsoft SQL Server\MSSQL17.SQLEXPRESS\MSSQL\DATA\NSDLProteanSG_log.ldf' , SIZE = 14163968KB , MAXSIZE = 2048GB , FILEGROWTH = 65536KB )
 WITH CATALOG_COLLATION = DATABASE_DEFAULT, LEDGER = OFF
GO
ALTER DATABASE [NSDLProteanSG] SET COMPATIBILITY_LEVEL = 170
GO
IF (1 = FULLTEXTSERVICEPROPERTY('IsFullTextInstalled'))
begin
EXEC [NSDLProteanSG].[dbo].[sp_fulltext_database] @action = 'enable'
end
GO
ALTER DATABASE [NSDLProteanSG] SET ANSI_NULL_DEFAULT OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET ANSI_NULLS OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET ANSI_PADDING OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET ANSI_WARNINGS OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET ARITHABORT OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET AUTO_CLOSE ON 
GO
ALTER DATABASE [NSDLProteanSG] SET AUTO_SHRINK OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET AUTO_UPDATE_STATISTICS ON 
GO
ALTER DATABASE [NSDLProteanSG] SET CURSOR_CLOSE_ON_COMMIT OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET CURSOR_DEFAULT  GLOBAL 
GO
ALTER DATABASE [NSDLProteanSG] SET CONCAT_NULL_YIELDS_NULL OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET NUMERIC_ROUNDABORT OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET QUOTED_IDENTIFIER OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET RECURSIVE_TRIGGERS OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET  DISABLE_BROKER 
GO
ALTER DATABASE [NSDLProteanSG] SET AUTO_UPDATE_STATISTICS_ASYNC OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET DATE_CORRELATION_OPTIMIZATION OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET TRUSTWORTHY OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET ALLOW_SNAPSHOT_ISOLATION OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET PARAMETERIZATION SIMPLE 
GO
ALTER DATABASE [NSDLProteanSG] SET READ_COMMITTED_SNAPSHOT OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET HONOR_BROKER_PRIORITY OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET RECOVERY SIMPLE 
GO
ALTER DATABASE [NSDLProteanSG] SET  MULTI_USER 
GO
ALTER DATABASE [NSDLProteanSG] SET PAGE_VERIFY CHECKSUM  
GO
ALTER DATABASE [NSDLProteanSG] SET DB_CHAINING OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET FILESTREAM( NON_TRANSACTED_ACCESS = OFF ) 
GO
ALTER DATABASE [NSDLProteanSG] SET TARGET_RECOVERY_TIME = 60 SECONDS 
GO
ALTER DATABASE [NSDLProteanSG] SET DELAYED_DURABILITY = DISABLED 
GO
ALTER DATABASE [NSDLProteanSG] SET OPTIMIZED_LOCKING = OFF 
GO
ALTER DATABASE [NSDLProteanSG] SET ACCELERATED_DATABASE_RECOVERY = OFF  
GO
ALTER DATABASE [NSDLProteanSG] SET QUERY_STORE = ON
GO
ALTER DATABASE [NSDLProteanSG] SET QUERY_STORE (OPERATION_MODE = READ_WRITE, CLEANUP_POLICY = (STALE_QUERY_THRESHOLD_DAYS = 30), DATA_FLUSH_INTERVAL_SECONDS = 900, INTERVAL_LENGTH_MINUTES = 60, MAX_STORAGE_SIZE_MB = 1000, QUERY_CAPTURE_MODE = AUTO, SIZE_BASED_CLEANUP_MODE = AUTO, MAX_PLANS_PER_QUERY = 200, WAIT_STATS_CAPTURE_MODE = ON)
GO
USE [NSDLProteanSG]
GO
/****** Object:  Table [dbo].[ExcludedPRAN]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ExcludedPRAN](
	[SrNo] [int] NOT NULL,
	[PRAN] [bigint] NOT NULL,
	[DuplicateCount] [int] NOT NULL,
	[Id] [bigint] NULL,
	[Reason] [nvarchar](512) NULL,
	[ExcludedOn] [datetime2](0) NULL,
 CONSTRAINT [PK_ExcludedPRAN] PRIMARY KEY CLUSTERED 
(
	[SrNo] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  UserDefinedFunction [dbo].[ufn_IsPranExcluded]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   FUNCTION [dbo].[ufn_IsPranExcluded]
(
    @Pran bigint
)
RETURNS TABLE
AS
RETURN
(
    SELECT Id
    FROM dbo.ExcludedPRAN
    WHERE Id = @Pran
);
GO
/****** Object:  Table [dbo].[CHANGE_SUBSCRIBER_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[CHANGE_SUBSCRIBER_DTLS](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TIER_TYPE_FLAG] [varchar](2) NULL,
	[CHANGE_DATE] [date] NULL,
	[CHANGE_TYPE_DES] [varchar](1500) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_FLAG]  AS (upper(ltrim(rtrim([TIER_TYPE_FLAG])))) PERSISTED,
	[NORM_CHANGE_TYPE]  AS (upper(ltrim(rtrim([CHANGE_TYPE_DES])))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[PRAN_MASTER]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[PRAN_MASTER](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TIER1_STATUS] [varchar](max) NULL,
	[TIER2_STATUS] [varchar](max) NULL,
	[TIER2_TAX_SAVER_STATUS] [varchar](max) NULL,
	[UPS_STATUS] [varchar](max) NULL,
	[GENERATION_DATE] [date] NULL,
	[INVESTMENT_CHOICE] [varchar](200) NULL,
	[SUBSCRIBER_FIRST_NAME] [varchar](100) NULL,
	[SUBSCRIBER_MIDDLE_NAME] [varchar](100) NULL,
	[SUBSCRIBER_LAST_NAME] [varchar](100) NULL,
	[SUBSCRIBER_CORR_ADDR_LN1] [varchar](200) NULL,
	[SUBSCRIBER_CORR_ADDR_LN2] [varchar](200) NULL,
	[SUBSCRIBER_CORR_ADDR_LN3] [varchar](200) NULL,
	[ROAD_STREET_NO] [varchar](100) NULL,
	[LANDMARK] [varchar](100) NULL,
	[SUBSCRIBER_CORR_ADDR_LN4] [varchar](200) NULL,
	[SUBSCRIBER_CORR_PIN_CODE] [numeric](8, 0) NULL,
	[SUBSCRIBER_CORR_STATE_CODE] [varchar](100) NULL,
	[SUBSCRIBER_CORR_COUNTRY_CODE] [varchar](100) NULL,
	[DDO_REG_NO] [varchar](20) NULL,
	[DDO_OFFICE_NAME] [varchar](200) NULL,
	[PAO_REG_NO] [numeric](10, 0) NULL,
	[PAO_NAME] [varchar](200) NULL,
	[IFA_STATUS] [varchar](10) NULL,
	[PAO_GOV_TYPE] [varchar](10) NULL,
	[PAO_TYPE] [varchar](10) NULL,
	[LANGUAGE_FLAG] [varchar](10) NULL,
	[SUBSCRIBER_HINDI_FIRST_NAME] [varchar](200) NULL,
	[SUBSCRIBER_HINDI_MIDDLE_NAME] [varchar](200) NULL,
	[SUBSCRIBER_HINDI_LAST_NAME] [varchar](200) NULL,
	[MOBILE_NUMBER] [numeric](14, 0) NULL,
	[EMAIL_ID] [varchar](200) NULL,
	[DOB] [date] NULL,
	[TIER1_VIRTUAL_ACCOUNT_STATUS] [varchar](max) NULL,
	[TIER2_VIRTUAL_ACCOUNT_STATUS] [varchar](max) NULL,
	[ImportId] [bigint] NOT NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[TOTAL_INV_DTLS_BLOCK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[TOTAL_INV_DTLS_BLOCK2](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[COST_OF_INVESTMENT] [decimal](22, 2) NULL,
	[VALUE_AT_NAV] [decimal](22, 2) NULL,
	[UNREALIZED_GAIN_LOSS] [decimal](22, 2) NULL,
	[RETURN_ON_INVESTMENT_XIRR] [varchar](20) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[NO_OF_CONTRIBUTION_LAST_FY] [numeric](9, 0) NULL,
	[FINANCIAL_YEAR_XIRR] [varchar](20) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[LEGACY_TOT_INST_DTLS_BLK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[LEGACY_TOT_INST_DTLS_BLK2](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[COST_OF_INVESTMENT] [decimal](22, 2) NULL,
	[VALUE_AT_NAV] [decimal](22, 2) NULL,
	[UNREALIZED_GAIN_LOSS] [decimal](22, 2) NULL,
	[RETURN_ON_INVESTMENT_XIRR] [varchar](20) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[NO_OF_CONTRIBUTION_LAST_FY] [numeric](9, 0) NULL,
	[FINANCIAL_YEAR_XIRR] [varchar](20) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  UserDefinedFunction [dbo].[ufn_StateT1SubscriberUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   FUNCTION [dbo].[ufn_StateT1SubscriberUniverse]
(
    @ImportId bigint
)
RETURNS TABLE
AS
RETURN
WITH T1Master AS
(
    SELECT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
),
T2Master AS
(
    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER2_STATUS, ''))), '') IS NOT NULL
),
ShiftedSubscriber AS
(
    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.CHANGE_SUBSCRIBER_DTLS
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE_FLAG, '')))) = 'T1'
      AND UPPER(LTRIM(RTRIM(ISNULL(CHANGE_TYPE_DES, '')))) IN
          ('INTER SECTOR SHIFTING', 'SUBSCRIBER SHIFTING', 'SUBSCRIBER SHIFT')
),
PositiveXirr AS
(
    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.TOTAL_INV_DTLS_BLOCK2
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE, '')))) = 'T1'
      AND TRY_CONVERT(decimal(18,6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0

    UNION

    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.LEGACY_TOT_INST_DTLS_BLK2
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND TRY_CONVERT(decimal(18,6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0
)
SELECT
    m.ImportId,
    m.PRAN,
    ROW_NUMBER() OVER (ORDER BY m.PRAN) AS RowNo
FROM T1Master m
INNER JOIN ShiftedSubscriber s
    ON s.ImportId = m.ImportId
   AND s.PRAN = m.PRAN
INNER JOIN PositiveXirr x
    ON x.ImportId = m.ImportId
   AND x.PRAN = m.PRAN
LEFT JOIN T2Master t2
    ON t2.ImportId = m.ImportId
   AND t2.PRAN = m.PRAN
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = m.PRAN
WHERE e.Id IS NULL
  AND t2.PRAN IS NULL;
GO
/****** Object:  View [dbo].[vw_State_SubscriberFlag]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   VIEW [dbo].[vw_State_SubscriberFlag]
AS
SELECT DISTINCT
    s.ImportId,
    TRY_CAST(s.[PRAN] AS bigint) AS PRAN,
    UPPER(LTRIM(RTRIM(s.[TIER_TYPE_FLAG]))) AS DATA_TIER
FROM dbo.CHANGE_SUBSCRIBER_DTLS s
WHERE TRY_CAST(s.[PRAN] AS bigint) IS NOT NULL
  AND UPPER(LTRIM(RTRIM(ISNULL(s.[CHANGE_TYPE_DES], '')))) = 'INTER SECTOR SHIFTING';
GO
/****** Object:  Table [dbo].[TOTAL_TXN_DTLS_PART2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[TOTAL_TXN_DTLS_PART2](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TRANSACTION_DETAILS_BLOCK_COUNT] [numeric](20, 0) NULL,
	[NUMBER_OF_SCHEMES] [numeric](20, 0) NULL,
	[CLOSING_BALANCE] [varchar](100) NULL,
	[SCHEME_NAME_1] [varchar](75) NULL,
	[SCHEME_UNITS_1] [decimal](20, 4) NULL,
	[SCHEME_AMOUNT_1] [decimal](22, 2) NULL,
	[SCHEME_NAME_2] [varchar](75) NULL,
	[SCHEME_UNITS_2] [decimal](20, 4) NULL,
	[SCHEME_AMOUNT_2] [decimal](22, 2) NULL,
	[SCHEME_NAME_3] [varchar](75) NULL,
	[SCHEME_UNITS_3] [decimal](20, 4) NULL,
	[SCHEME_AMOUNT_3] [decimal](22, 2) NULL,
	[FILLER_1] [varchar](max) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[STATEMENT_DATE] [date] NULL,
	[TIER_TYPE] [varchar](max) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[TXN_DTLS_PART]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[TXN_DTLS_PART](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TRANSACTION_BLOCK_COUNT] [numeric](20, 0) NULL,
	[NUMBER_OF_SCHEMES] [numeric](20, 0) NULL,
	[TRANS_DATE] [date] NULL,
	[PARTICULARS] [varchar](200) NULL,
	[WITHDRAWAL_DEDUCTION_UNITS] [decimal](22, 2) NULL,
	[SCHEME_NAME_1] [varchar](120) NULL,
	[SCHEME_AMOUNT_1] [decimal](22, 2) NULL,
	[SCHEME_NAV_1] [decimal](8, 4) NULL,
	[SCHEME_UNITS_1] [decimal](20, 4) NULL,
	[SCHEME_NAME_2] [varchar](120) NULL,
	[SCHEME_AMOUNT_2] [decimal](22, 2) NULL,
	[SCHEME_NAV_2] [decimal](8, 4) NULL,
	[SCHEME_UNITS_2] [decimal](20, 4) NULL,
	[SCHEME_NAME_3] [varchar](120) NULL,
	[SCHEME_AMOUNT_3] [decimal](22, 2) NULL,
	[SCHEME_NAV_3] [decimal](8, 4) NULL,
	[SCHEME_UNITS_3] [decimal](20, 4) NULL,
	[FILLER_1] [varchar](max) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UNIT_OPEN_BAL]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UNIT_OPEN_BAL](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TRANSACTION_BLOCK_COUNT] [numeric](20, 0) NULL,
	[NUMBER_OF_SCHEMES] [numeric](20, 0) NULL,
	[FROM_DATE] [date] NULL,
	[NARRATION] [varchar](100) NULL,
	[SCHEME_NAME_1] [varchar](75) NULL,
	[SCHEME_UNITS_1] [decimal](20, 4) NULL,
	[SCHEME_NAME_2] [varchar](75) NULL,
	[SCHEME_UNITS_2] [decimal](20, 4) NULL,
	[SCHEME_NAME_3] [varchar](75) NULL,
	[SCHEME_UNITS_3] [decimal](38, 18) NULL,
	[FILLER_1] [varchar](max) NULL,
	[FILLER_2] [varchar](max) NULL,
	[TIER_TYPE] [varchar](max) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[LEGACY_TXN_DTLS_PART]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[LEGACY_TXN_DTLS_PART](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TRANSACTION_BLOCK_COUNT] [numeric](20, 0) NULL,
	[NUMBER_OF_SCHEMES] [numeric](20, 0) NULL,
	[TRANS_DATE] [date] NULL,
	[PARTICULARS] [varchar](200) NULL,
	[WITHDRAWAL_DEDUCTION_UNITS] [decimal](22, 2) NULL,
	[SCHEME_NAME_1] [varchar](120) NULL,
	[SCHEME_AMOUNT_1] [decimal](22, 2) NULL,
	[SCHEME_NAV_1] [decimal](8, 4) NULL,
	[SCHEME_UNITS_1] [decimal](20, 4) NULL,
	[FILLER_1] [varchar](50) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[FILLER_5] [varchar](50) NULL,
	[FILLER_6] [varchar](50) NULL,
	[FILLER_7] [varchar](50) NULL,
	[FILLER_8] [varchar](50) NULL,
	[FILLER_9] [varchar](50) NULL,
	[FILLER_10] [varchar](50) NULL,
	[FILLER_11] [varchar](50) NULL,
	[FILLER_12] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[LEGACY_UNIT_OPEN_BAL]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[LEGACY_UNIT_OPEN_BAL](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TRANSACTION_BLOCK_COUNT] [numeric](20, 0) NULL,
	[NUMBER_OF_SCHEMES] [numeric](20, 0) NULL,
	[FROM_DATE] [date] NULL,
	[NARRATION] [varchar](100) NULL,
	[SCHEME_NAME] [varchar](75) NULL,
	[SCHEME_UNITS] [decimal](20, 4) NULL,
	[FILLER_1] [varchar](50) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[FILLER_5] [varchar](50) NULL,
	[FILLER_6] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[LEGACY_TOT_TXN_DTLS_PART2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[LEGACY_TOT_TXN_DTLS_PART2](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TRANSACTION_BLOCK_COUNT] [numeric](20, 0) NULL,
	[NUMBER_OF_SCHEMES] [numeric](20, 0) NULL,
	[CLOSING_BALANCE] [varchar](100) NULL,
	[SCHEME_NAME_1] [varchar](75) NULL,
	[SCHEME_UNITS_1] [decimal](20, 4) NULL,
	[SCHEME_AMOUNT_1] [decimal](22, 2) NULL,
	[FILLER_1] [varchar](50) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[FILLER_5] [varchar](50) NULL,
	[FILLER_6] [varchar](50) NULL,
	[FILLER_7] [varchar](50) NULL,
	[FILLER_8] [varchar](50) NULL,
	[FILLER_9] [varchar](50) NULL,
	[STATEMENT_DATE] [date] NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  View [dbo].[vw_State_Transaction_Normalized]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   vw_State_Transaction_Normalized
   ============================================================ */
CREATE   VIEW [dbo].[vw_State_Transaction_Normalized]
AS

-- UNIT_OPEN_BAL
SELECT
    u.ImportId,
    u.PRAN_BI AS PRAN,
    u.NORM_TIER_TYPE AS DATA_TIER,
    0 AS TXN_STAGE,
    u.[FROM_DATE] AS TXN_DATE,
    u.[Narration] AS TXN_PARTICULARS,
    CAST(NULL AS decimal(22, 2)) AS TXN_AMOUNT,
    CAST(NULL AS decimal(18, 4)) AS TXN_NAV,
    TRY_CAST(u.[SCHEME_UNITS_1] AS decimal(20, 4)) AS TXN_UNITS,
    u.[SCHEME_NAME_1] AS SCHEME_NAME,
    CAST(NULL AS decimal(22, 2)) AS WITHDRAWAL_DEDUCTION_UNITS,
    CAST(NULL AS decimal(22, 2)) AS CLOSING_BALANCE,
    'UNIT_OPEN_BAL' AS TXN_SOURCE
FROM dbo.UNIT_OPEN_BAL u
WHERE u.PRAN_BI IS NOT NULL

UNION ALL

-- LEGACY_UNIT_OPEN_BAL
SELECT
    u.ImportId,
    u.PRAN_BI,
    u.NORM_TIER_TYPE,
    0,
    u.[FROM_DATE],
    u.[Narration],
    CAST(NULL AS decimal(22, 2)),
    CAST(NULL AS decimal(18, 4)),
    TRY_CAST(u.[SCHEME_UNITS] AS decimal(20, 4)),
    u.[SCHEME_NAME],
    CAST(NULL AS decimal(22, 2)),
    CAST(NULL AS decimal(22, 2)),
    'LEGACY_UNIT_OPEN_BAL'
FROM dbo.LEGACY_UNIT_OPEN_BAL u
WHERE u.PRAN_BI IS NOT NULL

UNION ALL

-- TXN_DTLS_PART
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    1,
    t.[TRANS_DATE],
    t.[Particulars],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    TRY_CAST(t.[SCHEME_NAV_1] AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    TRY_CAST(t.[WITHDRAWAL_DEDUCTION_UNITS] AS decimal(22, 2)),
    CAST(NULL AS decimal(22, 2)),
    'TXN_DTLS_PART'
FROM dbo.TXN_DTLS_PART t
WHERE t.PRAN_BI IS NOT NULL

UNION ALL

-- LEGACY_TXN_DTLS_PART
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    1,
    t.[TRANS_DATE],
    t.[Particulars],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    TRY_CAST(t.[SCHEME_NAV_1] AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    TRY_CAST(t.[WITHDRAWAL_DEDUCTION_UNITS] AS decimal(22, 2)),
    CAST(NULL AS decimal(22, 2)),
    'LEGACY_TXN_DTLS_PART'
FROM dbo.LEGACY_TXN_DTLS_PART t
WHERE t.PRAN_BI IS NOT NULL

UNION ALL

-- TOTAL_TXN_DTLS_PART2
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    2,
    t.[STATEMENT_DATE],
    t.[CLOSING_BALANCE],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    CAST(NULL AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    CAST(NULL AS decimal(22, 2)),
    TRY_CAST(t.[CLOSING_BALANCE] AS decimal(22, 2)),
    'TOTAL_TXN_DTLS_PART2'
FROM dbo.TOTAL_TXN_DTLS_PART2 t
WHERE t.PRAN_BI IS NOT NULL

UNION ALL

-- LEGACY_TOT_TXN_DTLS_PART2
SELECT
    t.ImportId,
    t.PRAN_BI,
    t.NORM_TIER_TYPE,
    2,
    t.[STATEMENT_DATE],
    t.[CLOSING_BALANCE],
    TRY_CAST(t.[SCHEME_AMOUNT_1] AS decimal(22, 2)),
    CAST(NULL AS decimal(18, 4)),
    TRY_CAST(t.[SCHEME_UNITS_1] AS decimal(20, 4)),
    t.[SCHEME_NAME_1],
    CAST(NULL AS decimal(22, 2)),
    TRY_CAST(t.[CLOSING_BALANCE] AS decimal(22, 2)),
    'LEGACY_TOT_TXN_DTLS_PART2'
FROM dbo.LEGACY_TOT_TXN_DTLS_PART2 t
WHERE t.PRAN_BI IS NOT NULL;
GO
/****** Object:  View [dbo].[vw_State_ReportUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   VIEW [dbo].[vw_State_ReportUniverse]
AS
WITH T1Master AS
(
    SELECT *
    FROM dbo.PRAN_MASTER
    WHERE TRY_CAST([PRAN] AS bigint) IS NOT NULL
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
),
T2Master AS
(
    SELECT *
    FROM dbo.PRAN_MASTER
    WHERE TRY_CAST([PRAN] AS bigint) IS NOT NULL
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER2_STATUS, ''))), '') IS NOT NULL
),
T1PositiveXirr AS
(
    SELECT DISTINCT ImportId, TRY_CAST([PRAN] AS bigint) AS PRAN
    FROM dbo.TOTAL_INV_DTLS_BLOCK2
    WHERE TRY_CAST([PRAN] AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM([TIER_TYPE]))) = 'T1'
      AND TRY_CONVERT(decimal(18, 6), REPLACE([RETURN_ON_INVESTMENT_XIRR], ',', '')) > 0

    UNION

    SELECT DISTINCT ImportId, TRY_CAST([PRAN] AS bigint)
    FROM dbo.LEGACY_TOT_INST_DTLS_BLK2
    WHERE TRY_CAST([PRAN] AS bigint) IS NOT NULL
      AND TRY_CONVERT(decimal(18, 6), REPLACE([RETURN_ON_INVESTMENT_XIRR], ',', '')) > 0
),
T2PositiveXirr AS
(
    SELECT DISTINCT ImportId, TRY_CAST([PRAN] AS bigint) AS PRAN
    FROM dbo.TOTAL_INV_DTLS_BLOCK2
    WHERE TRY_CAST([PRAN] AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM([TIER_TYPE]))) = 'T2'
      AND TRY_CONVERT(decimal(18, 6), REPLACE([RETURN_ON_INVESTMENT_XIRR], ',', '')) > 0
)
SELECT
    'T1' AS REPORT_TIER,
    'T1' AS DATA_TIER,
    CAST(CASE WHEN sf.PRAN IS NULL THEN 0 ELSE 1 END AS bit) AS IS_SUBSCRIBER,
    m.ImportId,
    TRY_CAST(m.[PRAN] AS bigint) AS PRAN,
    m.TIER1_STATUS AS [Tier-1 Status],
    m.TIER2_STATUS AS [Tier-2 Status],
    m.TIER2_TAX_SAVER_STATUS AS [Tier-2 Tax Saver Status],
    m.UPS_STATUS AS [UPS Status],
    m.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    m.TIER2_VIRTUAL_ACCOUNT_STATUS AS [Tier-2 Virtual Account status],
    m.GENERATION_DATE AS [Generation Date],
    m.INVESTMENT_CHOICE AS [Investment Choice],
    m.SUBSCRIBER_FIRST_NAME AS [Subscriber First Name],
    m.SUBSCRIBER_MIDDLE_NAME AS [Subscriber Middle Name],
    m.SUBSCRIBER_LAST_NAME AS [Subscriber Last Name],
    m.SUBSCRIBER_CORR_ADDR_LN1 AS [Subscriber Correspondence Address Line 1],
    m.SUBSCRIBER_CORR_ADDR_LN2 AS [Subscriber Correspondence Address Line 2],
    m.SUBSCRIBER_CORR_ADDR_LN3 AS [Subscriber Correspondence Address Line 3],
    m.ROAD_STREET_NO AS [Road/Street No.],
    m.LANDMARK AS [Landmark],
    m.SUBSCRIBER_CORR_ADDR_LN4 AS [Subscriber Correspondence Address Line 4],
    m.SUBSCRIBER_CORR_PIN_CODE AS [Subscriber Correspondence PIN Code],
    m.SUBSCRIBER_CORR_STATE_CODE AS [Subscriber Correspondence State Code],
    m.SUBSCRIBER_CORR_COUNTRY_CODE AS [Subscriber Correspondence Country Code],
    m.DDO_REG_NO AS [DDO Reg No],
    m.DDO_OFFICE_NAME AS [DDO Office Name],
    m.PAO_REG_NO AS [PAO Reg. No],
    m.PAO_NAME AS [PAO Name],
    m.IFA_STATUS AS [IFA Status],
    m.PAO_GOV_TYPE AS [pao_gov_type],
    m.PAO_TYPE AS [pao_type],
    m.LANGUAGE_FLAG AS [Language Flag],
    m.SUBSCRIBER_HINDI_FIRST_NAME AS [Subscriber Hindi First Name],
    m.SUBSCRIBER_HINDI_MIDDLE_NAME AS [Subscriber Hindi Middle Name],
    m.SUBSCRIBER_HINDI_LAST_NAME AS [Subscriber Hindi Last Name],
    m.MOBILE_NUMBER AS [Subscriber Mobile Number],
    m.EMAIL_ID AS [Subscriber e-mail ID],
    m.DOB AS [DOB]
FROM T1Master m
INNER JOIN T1PositiveXirr px
    ON px.ImportId = m.ImportId
   AND px.PRAN = TRY_CAST(m.[PRAN] AS bigint)
LEFT JOIN dbo.vw_State_SubscriberFlag sf
    ON sf.ImportId = m.ImportId
   AND sf.PRAN = TRY_CAST(m.[PRAN] AS bigint)
   AND sf.DATA_TIER = 'T1'
LEFT JOIN T2Master t2
    ON t2.ImportId = m.ImportId
   AND TRY_CAST(t2.[PRAN] AS bigint) = TRY_CAST(m.[PRAN] AS bigint)
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = TRY_CAST(m.[PRAN] AS bigint)
WHERE e.Id IS NULL
  AND t2.[PRAN] IS NULL

UNION ALL

SELECT
    'T2',
    'T2',
    CAST(CASE WHEN sf.PRAN IS NULL THEN 0 ELSE 1 END AS bit),
    m.ImportId,
    TRY_CAST(m.[PRAN] AS bigint),
    m.TIER1_STATUS AS [Tier-1 Status],
    m.TIER2_STATUS AS [Tier-2 Status],
    m.TIER2_TAX_SAVER_STATUS AS [Tier-2 Tax Saver Status],
    m.UPS_STATUS AS [UPS Status],
    m.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    m.TIER2_VIRTUAL_ACCOUNT_STATUS AS [Tier-2 Virtual Account status],
    m.GENERATION_DATE AS [Generation Date],
    m.INVESTMENT_CHOICE AS [Investment Choice],
    m.SUBSCRIBER_FIRST_NAME AS [Subscriber First Name],
    m.SUBSCRIBER_MIDDLE_NAME AS [Subscriber Middle Name],
    m.SUBSCRIBER_LAST_NAME AS [Subscriber Last Name],
    m.SUBSCRIBER_CORR_ADDR_LN1 AS [Subscriber Correspondence Address Line 1],
    m.SUBSCRIBER_CORR_ADDR_LN2 AS [Subscriber Correspondence Address Line 2],
    m.SUBSCRIBER_CORR_ADDR_LN3 AS [Subscriber Correspondence Address Line 3],
    m.ROAD_STREET_NO AS [Road/Street No.],
    m.LANDMARK AS [Landmark],
    m.SUBSCRIBER_CORR_ADDR_LN4 AS [Subscriber Correspondence Address Line 4],
    m.SUBSCRIBER_CORR_PIN_CODE AS [Subscriber Correspondence PIN Code],
    m.SUBSCRIBER_CORR_STATE_CODE AS [Subscriber Correspondence State Code],
    m.SUBSCRIBER_CORR_COUNTRY_CODE AS [Subscriber Correspondence Country Code],
    m.DDO_REG_NO AS [DDO Reg No],
    m.DDO_OFFICE_NAME AS [DDO Office Name],
    m.PAO_REG_NO AS [PAO Reg. No],
    m.PAO_NAME AS [PAO Name],
    m.IFA_STATUS AS [IFA Status],
    m.PAO_GOV_TYPE AS [pao_gov_type],
    m.PAO_TYPE AS [pao_type],
    m.LANGUAGE_FLAG AS [Language Flag],
    m.SUBSCRIBER_HINDI_FIRST_NAME AS [Subscriber Hindi First Name],
    m.SUBSCRIBER_HINDI_MIDDLE_NAME AS [Subscriber Hindi Middle Name],
    m.SUBSCRIBER_HINDI_LAST_NAME AS [Subscriber Hindi Last Name],
    m.MOBILE_NUMBER AS [Subscriber Mobile Number],
    m.EMAIL_ID AS [Subscriber e-mail ID],
    m.DOB AS [DOB]
FROM T2Master m
INNER JOIN T2PositiveXirr px
    ON px.ImportId = m.ImportId
   AND px.PRAN = TRY_CAST(m.[PRAN] AS bigint)
LEFT JOIN dbo.vw_State_SubscriberFlag sf
    ON sf.ImportId = m.ImportId
   AND sf.PRAN = TRY_CAST(m.[PRAN] AS bigint)
   AND sf.DATA_TIER = 'T2'
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = TRY_CAST(m.[PRAN] AS bigint)
WHERE e.Id IS NULL

UNION ALL

SELECT
    'T2',
    'T1',
    CAST(CASE WHEN sf.PRAN IS NULL THEN 0 ELSE 1 END AS bit),
    m.ImportId,
    TRY_CAST(m.[PRAN] AS bigint),
    m.TIER1_STATUS AS [Tier-1 Status],
    m.TIER2_STATUS AS [Tier-2 Status],
    m.TIER2_TAX_SAVER_STATUS AS [Tier-2 Tax Saver Status],
    m.UPS_STATUS AS [UPS Status],
    m.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    m.TIER2_VIRTUAL_ACCOUNT_STATUS AS [Tier-2 Virtual Account status],
    m.GENERATION_DATE AS [Generation Date],
    m.INVESTMENT_CHOICE AS [Investment Choice],
    m.SUBSCRIBER_FIRST_NAME AS [Subscriber First Name],
    m.SUBSCRIBER_MIDDLE_NAME AS [Subscriber Middle Name],
    m.SUBSCRIBER_LAST_NAME AS [Subscriber Last Name],
    m.SUBSCRIBER_CORR_ADDR_LN1 AS [Subscriber Correspondence Address Line 1],
    m.SUBSCRIBER_CORR_ADDR_LN2 AS [Subscriber Correspondence Address Line 2],
    m.SUBSCRIBER_CORR_ADDR_LN3 AS [Subscriber Correspondence Address Line 3],
    m.ROAD_STREET_NO AS [Road/Street No.],
    m.LANDMARK AS [Landmark],
    m.SUBSCRIBER_CORR_ADDR_LN4 AS [Subscriber Correspondence Address Line 4],
    m.SUBSCRIBER_CORR_PIN_CODE AS [Subscriber Correspondence PIN Code],
    m.SUBSCRIBER_CORR_STATE_CODE AS [Subscriber Correspondence State Code],
    m.SUBSCRIBER_CORR_COUNTRY_CODE AS [Subscriber Correspondence Country Code],
    m.DDO_REG_NO AS [DDO Reg No],
    m.DDO_OFFICE_NAME AS [DDO Office Name],
    m.PAO_REG_NO AS [PAO Reg. No],
    m.PAO_NAME AS [PAO Name],
    m.IFA_STATUS AS [IFA Status],
    m.PAO_GOV_TYPE AS [pao_gov_type],
    m.PAO_TYPE AS [pao_type],
    m.LANGUAGE_FLAG AS [Language Flag],
    m.SUBSCRIBER_HINDI_FIRST_NAME AS [Subscriber Hindi First Name],
    m.SUBSCRIBER_HINDI_MIDDLE_NAME AS [Subscriber Hindi Middle Name],
    m.SUBSCRIBER_HINDI_LAST_NAME AS [Subscriber Hindi Last Name],
    m.MOBILE_NUMBER AS [Subscriber Mobile Number],
    m.EMAIL_ID AS [Subscriber e-mail ID],
    m.DOB AS [DOB]
FROM T1Master m
INNER JOIN T1PositiveXirr px
    ON px.ImportId = m.ImportId
   AND px.PRAN = TRY_CAST(m.[PRAN] AS bigint)
INNER JOIN T2Master t2
    ON t2.ImportId = m.ImportId
   AND TRY_CAST(t2.[PRAN] AS bigint) = TRY_CAST(m.[PRAN] AS bigint)
LEFT JOIN dbo.vw_State_SubscriberFlag sf
    ON sf.ImportId = m.ImportId
   AND sf.PRAN = TRY_CAST(m.[PRAN] AS bigint)
   AND sf.DATA_TIER = 'T1'
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = TRY_CAST(m.[PRAN] AS bigint)
WHERE e.Id IS NULL;
GO
/****** Object:  Table [dbo].[NOM_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[NOM_DTLS](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[NOMINEE_NAME_1] [varchar](175) NULL,
	[PERCENTAGE_1] [decimal](8, 4) NULL,
	[NOMINEE_NAME_2] [varchar](175) NULL,
	[PERCENTAGE_2] [decimal](8, 4) NULL,
	[NOMINEE_NAME_3] [varchar](175) NULL,
	[PERCENTAGE_3] [decimal](8, 4) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  View [dbo].[vw_State_Nominee_Normalized]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   vw_State_Nominee_Normalized
   ============================================================ */
CREATE   VIEW [dbo].[vw_State_Nominee_Normalized]
AS
SELECT
    n.ImportId,
    n.PRAN_BI AS PRAN,
    n.NORM_TIER_TYPE AS DATA_TIER,
    1 AS NOMINEE_ROW,
    n.[NOMINEE_NAME_1] AS NOMINEE_NAME,
    TRY_CAST(n.[PERCENTAGE_1] AS decimal(9, 2)) AS NOMINEE_PERCENTAGE
FROM dbo.NOM_DTLS n
WHERE n.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(n.[NOMINEE_NAME_1], ''))), '') IS NOT NULL

UNION ALL

SELECT
    n.ImportId,
    n.PRAN_BI,
    n.NORM_TIER_TYPE,
    2,
    n.[NOMINEE_NAME_2],
    TRY_CAST(n.[PERCENTAGE_2] AS decimal(9, 2))
FROM dbo.NOM_DTLS n
WHERE n.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(n.[NOMINEE_NAME_2], ''))), '') IS NOT NULL

UNION ALL

SELECT
    n.ImportId,
    n.PRAN_BI,
    n.NORM_TIER_TYPE,
    3,
    n.[NOMINEE_NAME_3],
    TRY_CAST(n.[PERCENTAGE_3] AS decimal(9, 2))
FROM dbo.NOM_DTLS n
WHERE n.PRAN_BI IS NOT NULL
  AND NULLIF(LTRIM(RTRIM(ISNULL(n.[NOMINEE_NAME_3], ''))), '') IS NOT NULL;
GO
/****** Object:  Table [dbo].[INVESTMENT_DETAILS_BLOCK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[INVESTMENT_DETAILS_BLOCK2](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[STATEMENT_TO_DATE] [date] NULL,
	[PFM_SCHEME] [varchar](120) NULL,
	[TOTAL_CONTRIBUTION] [decimal](22, 2) NULL,
	[TOTAL_UNITS] [decimal](20, 4) NULL,
	[LATEST_NAV] [decimal](8, 4) NULL,
	[NAV_DATE] [date] NULL,
	[VALUE_AT_NAV] [decimal](22, 2) NULL,
	[UNREALIZED_GAIN_LOSS] [decimal](22, 2) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[SCHEME_PREF_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[SCHEME_PREF_DTLS](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[SCHEME_NAME] [varchar](120) NULL,
	[SCHEME_PERCENTAGE] [decimal](20, 4) NULL,
	[SCHEME_NO] [varchar](75) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[LEGACY_INVST_DTLS_BLK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[LEGACY_INVST_DTLS_BLK2](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[STATEMENT_TO_DATE] [date] NULL,
	[PFM_SCHEME] [varchar](120) NULL,
	[TOTAL_CONTRIBUTION] [decimal](22, 2) NULL,
	[TOTAL_UNITS] [decimal](20, 4) NULL,
	[LATEST_NAV] [decimal](8, 4) NULL,
	[NAV_DATE] [date] NULL,
	[VALUE_AT_NAV] [decimal](22, 2) NULL,
	[UNREALIZED_GAIN_LOSS] [decimal](22, 2) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  View [dbo].[vw_State_SchemeSummary_Normalized]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   vw_State_SchemeSummary_Normalized
   ============================================================ */
CREATE   VIEW [dbo].[vw_State_SchemeSummary_Normalized]
AS

WITH CurrentScheme AS
(
    SELECT
        d.ImportId,
        d.PRAN_BI AS PRAN,
        d.NORM_TIER_TYPE AS DATA_TIER,
        d.[STATEMENT_TO_DATE] AS STATEMENT_TO_DATE,
        LTRIM(RTRIM(d.[PFM_SCHEME])) AS SCHEME_NAME,
        TRY_CAST(d.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TOTAL_CONTRIBUTION,
        TRY_CAST(d.[TOTAL_UNITS] AS decimal(20, 4)) AS TOTAL_UNITS,
        TRY_CAST(d.[LATEST_NAV] AS decimal(18, 4)) AS LATEST_NAV,
        d.[NAV_DATE] AS NAV_DATE,
        TRY_CAST(d.[VALUE_AT_NAV] AS decimal(22, 2)) AS VALUE_AT_NAV,
        TRY_CAST(d.[UNREALIZED_GAIN_LOSS] AS decimal(22, 2)) AS UNREALIZED_GAIN_LOSS,
        'CURRENT' AS SCHEME_SOURCE
    FROM dbo.INVESTMENT_DETAILS_BLOCK2 d
    WHERE d.PRAN_BI IS NOT NULL
),

LegacyScheme AS
(
    SELECT
        d.ImportId,
        d.PRAN_BI AS PRAN,
        v.DATA_TIER,
        d.[STATEMENT_TO_DATE] AS STATEMENT_TO_DATE,
        LTRIM(RTRIM(d.[PFM_SCHEME])) AS SCHEME_NAME,
        TRY_CAST(d.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TOTAL_CONTRIBUTION,
        TRY_CAST(d.[TOTAL_UNITS] AS decimal(20, 4)) AS TOTAL_UNITS,
        TRY_CAST(d.[LATEST_NAV] AS decimal(18, 4)) AS LATEST_NAV,
        d.[NAV_DATE] AS NAV_DATE,
        TRY_CAST(d.[VALUE_AT_NAV] AS decimal(22, 2)) AS VALUE_AT_NAV,
        TRY_CAST(d.[UNREALIZED_GAIN_LOSS] AS decimal(22, 2)) AS UNREALIZED_GAIN_LOSS,
        'LEGACY' AS SCHEME_SOURCE
    FROM dbo.LEGACY_INVST_DTLS_BLK2 d
    CROSS APPLY (VALUES ('T1'), ('T2')) v(DATA_TIER)
    WHERE d.PRAN_BI IS NOT NULL
),

Combined AS
(
    SELECT * FROM CurrentScheme
    UNION ALL
    SELECT * FROM LegacyScheme
),

PrefDedup AS
(
    SELECT *
    FROM
    (
        SELECT
            p.ImportId,
            p.PRAN_BI AS PRAN,
            p.NORM_TIER_TYPE AS DATA_TIER,
            LTRIM(RTRIM(p.[SCHEME_NAME])) AS SCHEME_NAME,
            TRY_CAST(p.[SCHEME_PERCENTAGE] AS decimal(20, 4)) AS SCHEME_PERCENTAGE,
            p.[SCHEME_NO],
            ROW_NUMBER() OVER
            (
                PARTITION BY
                    p.ImportId,
                    p.PRAN_BI,
                    p.NORM_TIER_TYPE,
                    LTRIM(RTRIM(p.[SCHEME_NAME]))
                ORDER BY (SELECT 1)
            ) AS rn
        FROM dbo.SCHEME_PREF_DTLS p
    ) x
    WHERE rn = 1
),

SchemeCount AS
(
    SELECT
        ImportId,
        PRAN,
        DATA_TIER,
        COUNT(DISTINCT SCHEME_NAME) AS SCHEME_COUNT
    FROM Combined
    GROUP BY ImportId, PRAN, DATA_TIER
),

FinalData AS
(
    SELECT
        c.ImportId,
        c.PRAN,
        c.DATA_TIER,
        c.STATEMENT_TO_DATE,
        c.SCHEME_NAME,
        c.TOTAL_CONTRIBUTION,
        c.TOTAL_UNITS,
        c.LATEST_NAV,
        c.NAV_DATE,
        c.VALUE_AT_NAV,
        c.UNREALIZED_GAIN_LOSS,

        p.SCHEME_PERCENTAGE AS ALLOCATION,
        p.SCHEME_NO,

        sc.SCHEME_COUNT,
        c.SCHEME_SOURCE,

        ISNULL(
            TRY_CAST(REPLACE(p.SCHEME_NO, 'Scheme', '') AS int),
            999
        ) AS ROW_NO

    FROM Combined c

    LEFT JOIN PrefDedup p
        ON p.ImportId = c.ImportId
       AND p.PRAN = c.PRAN
       AND p.DATA_TIER = c.DATA_TIER
       AND p.SCHEME_NAME = c.SCHEME_NAME

    LEFT JOIN SchemeCount sc
        ON sc.ImportId = c.ImportId
       AND sc.PRAN = c.PRAN
       AND sc.DATA_TIER = c.DATA_TIER
)

SELECT *
FROM
(
    SELECT *,
           ROW_NUMBER() OVER
           (
               PARTITION BY ImportId, PRAN, DATA_TIER, SCHEME_NAME
               ORDER BY ROW_NO
           ) AS rn
    FROM FinalData
) t
WHERE rn = 1;
GO
/****** Object:  View [dbo].[vw_PRAN_CLASSIFICATION]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO


/* ============================================================
   vw_PRAN_CLASSIFICATION
   ============================================================ */
CREATE   VIEW [dbo].[vw_PRAN_CLASSIFICATION]
AS
SELECT
    pm.ImportId,
    pm.PRAN_BI AS PRAN,
    pm.PRAN_BI,

    CASE
        WHEN EXISTS
        (
            SELECT 1
            FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE cs.ImportId = pm.ImportId
              AND cs.PRAN_BI  = pm.PRAN_BI
              AND cs.NORM_CHANGE_TYPE = N'SUBSCRIBER SHIFT'
        )
        THEN 'SUBSCRIBER'

        WHEN EXISTS
        (
            SELECT 1
            FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE cs.ImportId = pm.ImportId
              AND cs.PRAN_BI  = pm.PRAN_BI
              AND cs.NORM_CHANGE_TYPE = N'CHANGE IN SCHEME PREFERENCE'
        )
        THEN 'SCHEME'

        ELSE 'NON_SUBSCRIBER'
    END AS PRAN_TYPE

FROM dbo.PRAN_MASTER pm
WHERE pm.PRAN_BI IS NOT NULL
  AND NOT
  (
      UPPER(LTRIM(RTRIM(ISNULL(pm.TIER1_STATUS, '')))) = 'ACTIVE'
      AND
      UPPER(LTRIM(RTRIM(ISNULL(pm.TIER2_STATUS, '')))) = 'ACTIVE'
  );
GO
/****** Object:  View [dbo].[vw_State_T1SubscriberUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO





CREATE VIEW [dbo].[vw_State_T1SubscriberUniverse]
AS
SELECT
    t1.ImportId,
    CAST(t1.[SUBSCRIBER_CORR_PIN_CODE] AS VARCHAR(20)) + CAST(TRY_CAST(t1.PRAN AS BIGINT) AS VARCHAR(20)) + 'T1' AS SID,

    -- ✅ Image Path
    'QR Codes\' 
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '') 
      AS NVARCHAR(10)
    ) 
    + '.png' AS ImagePath,

    -- ✅ PRAN + Classification
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    TRY_CAST(t1.PRAN AS bigint) AS Id,
    pc.PRAN_TYPE AS [PRAN Classification],

    -- ✅ Status Fields
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    -- ✅ Virtual Accounts
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],

    -- ✅ Dates & Choice
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), 
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    -- ✅ Name
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

    -- ✅ Address (Formatted)
    CONCAT_WS(CHAR(13) + CHAR(10),

    -- Line 1
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')),

    -- Line 2
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')),

    -- Line 3
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')),

    -- Road / Street
    COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
             NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),

    -- Landmark
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
             NULLIF(LTRIM(RTRIM(t2.LANDMARK)), '')),

    -- Line 4 (City / District etc.)
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),

    -- State + PIN (combined)
    CONCAT(
        COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 ''),
        ' - ',
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '')
    ),

    -- Country
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), ''))

) AS Address,

    -- ✅ Contact & Office Details (per-tier; t1=T1 row, t2=T2 row)
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],

    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No T1],
    NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '') AS [DDO Reg No T2],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name T1],
    NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '') AS [DDO Office Name T2],
    t1.PAO_REG_NO AS [PAO Reg. No T1],
    t2.PAO_REG_NO AS [PAO Reg. No T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '') AS [PAO Name T2],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status T1],
    NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '') AS [IFA Status T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '') AS [pao_gov_type T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '') AS [pao_type T2],
    t1.GENERATION_DATE AS [Generation Date T1],
    t2.GENERATION_DATE AS [Generation Date T2],
    NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), '') AS [Investment Choice T1],
    NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '') AS [Investment Choice T2],
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name],
    t1.PAO_REG_NO AS [PAO Reg. No],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type],

    -- ✅ Language & Hindi Names
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), 
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],

    -- ✅ Contact
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), 
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],

    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1

LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND t2.NORM_TIER_TYPE = N'T2'

-- ✅ PRAN Classification JOIN
LEFT JOIN dbo.vw_PRAN_CLASSIFICATION pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN = TRY_CAST(t1.PRAN AS BIGINT)
   

LEFT JOIN dbo.ExcludedPRAN e
    ON e.PRAN = TRY_CAST(t1.PRAN AS bigint)

WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND t1.NORM_TIER_TYPE = N'T1'
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.PRAN IS NULL
  AND pc.PRAN_TYPE = 'SUBSCRIBER'


GO
/****** Object:  View [dbo].[vw_PRAN_CLASSIFICATION_T2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO



CREATE VIEW [dbo].[vw_PRAN_CLASSIFICATION_T2]
AS
SELECT
    pm.ImportId,

    -- 🔹 Normalized PRAN
    TRY_CAST(pm.PRAN AS BIGINT) AS PRAN,

    -- 🔹 Tier Status (CRITICAL for downstream logic)
    UPPER(LTRIM(RTRIM(ISNULL(pm.TIER1_STATUS, '')))) AS T1_STATUS,
    UPPER(LTRIM(RTRIM(ISNULL(pm.TIER2_STATUS, '')))) AS T2_STATUS,

    -- 🔹 Flag → whether T1 should be included with T2
    CASE 
        WHEN UPPER(LTRIM(RTRIM(ISNULL(pm.TIER1_STATUS, '')))) = 'ACTIVE' THEN 1
        ELSE 0
    END AS HasT1,

    -- 🔹 PRAN Classification
    CASE
        -- Subscriber
        WHEN EXISTS (
            SELECT 1
            FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE TRY_CAST(cs.PRAN AS BIGINT) = TRY_CAST(pm.PRAN AS BIGINT)
              AND cs.ImportId = pm.ImportId
              AND UPPER(LTRIM(RTRIM(cs.CHANGE_TYPE_DES))) IN 
              (
                  'SUBSCRIBER SHIFT'
              )
        )
        THEN 'SUBSCRIBER'

        -- Scheme
        WHEN EXISTS (
            SELECT 1
            FROM dbo.CHANGE_SUBSCRIBER_DTLS cs
            WHERE TRY_CAST(cs.PRAN AS BIGINT) = TRY_CAST(pm.PRAN AS BIGINT)
              AND cs.ImportId = pm.ImportId
              AND cs.NORM_CHANGE_TYPE = N'CHANGE IN SCHEME PREFERENCE'
        )
        THEN 'SCHEME'

        -- Default
        ELSE 'NON_SUBSCRIBER'
    END AS PRAN_TYPE

FROM dbo.PRAN_MASTER pm

WHERE 
    TRY_CAST(pm.PRAN AS BIGINT) IS NOT NULL

    -- 🔥 Core filter → only T2 ACTIVE PRANs drive this view
    AND UPPER(LTRIM(RTRIM(ISNULL(pm.TIER2_STATUS, '')))) = 'ACTIVE';
GO
/****** Object:  View [dbo].[vw_State_T2SubscriberUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO









CREATE VIEW [dbo].[vw_State_T2SubscriberUniverse]
AS
SELECT
    t1.ImportId,

    -- ✅ Image Path
    'QR Codes\' 
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '') 
      AS NVARCHAR(10)
    ) 
    + '.png' AS ImagePath,

    -- ✅ PRAN + Classification
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    TRY_CAST(t1.PRAN AS bigint) AS Id,
    pc.PRAN_TYPE AS [PRAN Classification],

    -- ✅ Status Fields
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    -- ✅ Virtual Accounts
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.[TIER2_VIRTUAL_ACCOUNT_STATUS], t1.[TIER2_VIRTUAL_ACCOUNT_STATUS]) AS [Tier-2 Virtual Account status],

    -- ✅ Dates & Choice
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), 
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    -- ✅ Name
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

   CONCAT_WS(CHAR(13) + CHAR(10),

        -- Line 1
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')),
        ''),

        -- Line 2
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')),
        ''),

        -- Line 3
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')),
        ''),

        -- Road + Landmark
        NULLIF(
            CONCAT_WS(', ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
                         NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),
                COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
                         NULLIF(LTRIM(RTRIM(t2.LANDMARK)), ''))
            ),
        ''),

        -- City + State
        NULLIF(
            CONCAT_WS(', ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''))
            ),
        ''),

        -- PIN + Country
        NULLIF(
            CONCAT_WS(' - ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), '')),
                COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                         t2.SUBSCRIBER_CORR_PIN_CODE)
            ),
        '')

    ) AS Address,

    -- ✅ Contact & Office Details (per-tier; do not COALESCE T2 over T1 for reports)
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],

    NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '') AS [DDO Reg No T1],
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No T2],
    NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '') AS [DDO Office Name T1],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name T2],
    t2.PAO_REG_NO AS [PAO Reg. No T1],
    t1.PAO_REG_NO AS [PAO Reg. No T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '') AS [PAO Name T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name T2],
    NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '') AS [IFA Status T1],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '') AS [pao_gov_type T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '') AS [pao_type T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type T2],
    t2.GENERATION_DATE AS [Generation Date T1],
    t1.GENERATION_DATE AS [Generation Date T2],
    NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '') AS [Investment Choice T1],
    NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), '') AS [Investment Choice T2],

    -- Legacy single column = T2 profile (anchor row) — prefer SP pivot for Crystal T1/T2 blocks
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name],
    t1.PAO_REG_NO AS [PAO Reg. No],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type],

    -- ✅ Language & Hindi Names
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), 
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],

    -- ✅ Contact
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), 
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],

    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1

LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND t2.NORM_TIER_TYPE = N'T1'

-- ✅ PRAN Classification JOIN
LEFT JOIN dbo.vw_PRAN_CLASSIFICATION_T2 pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN = TRY_CAST(t1.PRAN AS BIGINT)
   

LEFT JOIN dbo.ExcludedPRAN e
    ON e.PRAN = TRY_CAST(t1.PRAN AS bigint)

WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND t1.NORM_TIER_TYPE = N'T2'
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER2_STATUS, ''))), '') IS NOT NULL
  AND e.PRAN IS NULL
  AND pc.PRAN_TYPE = 'SUBSCRIBER';
GO
/****** Object:  View [dbo].[vw_State_SchemeSummary_NormalizedT2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE VIEW [dbo].[vw_State_SchemeSummary_NormalizedT2]
AS

WITH CurrentScheme AS
(
    SELECT
        d.ImportId,
        TRY_CAST(d.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(d.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(d.[TIER_TYPE]))) AS DATA_TIER,
        TRY_CONVERT(date, d.[STATEMENT_TO_DATE]) AS STATEMENT_TO_DATE,
        d.[PFM_SCHEME] AS SCHEME_NAME,
        TRY_CAST(d.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TOTAL_CONTRIBUTION,
        TRY_CAST(d.[TOTAL_UNITS] AS decimal(20, 4)) AS TOTAL_UNITS,
        TRY_CAST(d.[LATEST_NAV] AS decimal(18, 4)) AS LATEST_NAV,
        TRY_CONVERT(date, d.[NAV_DATE], 105) AS NAV_DATE,
        TRY_CAST(d.[VALUE_AT_NAV] AS decimal(22, 2)) AS VALUE_AT_NAV,
        TRY_CAST(d.[UNREALIZED_GAIN_LOSS] AS decimal(22, 2)) AS UNREALIZED_GAIN_LOSS,
        'CURRENT' AS SCHEME_SOURCE
    FROM dbo.INVESTMENT_DETAILS_BLOCK2 d
    WHERE TRY_CAST(d.[PRAN] AS bigint) IS NOT NULL
),

LegacyScheme AS
(
    SELECT
        d.ImportId,
        TRY_CAST(d.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(d.[PRAN] AS bigint) AS Id,
        'T2' AS DATA_TIER,
        TRY_CONVERT(date, d.[STATEMENT_TO_DATE]) AS STATEMENT_TO_DATE,
        d.[PFM_SCHEME] AS SCHEME_NAME,
        TRY_CAST(d.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TOTAL_CONTRIBUTION,
        TRY_CAST(d.[TOTAL_UNITS] AS decimal(20, 4)) AS TOTAL_UNITS,
        TRY_CAST(d.[LATEST_NAV] AS decimal(18, 4)) AS LATEST_NAV,
        TRY_CONVERT(date, d.[NAV_DATE], 105) AS NAV_DATE,
        TRY_CAST(d.[VALUE_AT_NAV] AS decimal(22, 2)) AS VALUE_AT_NAV,
        TRY_CAST(d.[UNREALIZED_GAIN_LOSS] AS decimal(22, 2)) AS UNREALIZED_GAIN_LOSS,
        'LEGACY' AS SCHEME_SOURCE
    FROM dbo.LEGACY_INVST_DTLS_BLK2 d
    WHERE TRY_CAST(d.[PRAN] AS bigint) IS NOT NULL
),

Combined AS
(
    SELECT
        ImportId,
        PRAN,
        Id,
        DATA_TIER,
        STATEMENT_TO_DATE,
        SCHEME_NAME,
        TOTAL_CONTRIBUTION,
        TOTAL_UNITS,
        LATEST_NAV,
        NAV_DATE,
        VALUE_AT_NAV,
        UNREALIZED_GAIN_LOSS,
        SCHEME_SOURCE
    FROM CurrentScheme

    UNION ALL

    SELECT
        ImportId,
        PRAN,
        Id,
        DATA_TIER,
        STATEMENT_TO_DATE,
        SCHEME_NAME,
        TOTAL_CONTRIBUTION,
        TOTAL_UNITS,
        LATEST_NAV,
        NAV_DATE,
        VALUE_AT_NAV,
        UNREALIZED_GAIN_LOSS,
        SCHEME_SOURCE
    FROM LegacyScheme
),

SchemeCount AS
(
    SELECT
        ImportId,
        PRAN,
        DATA_TIER,
        COUNT(*) AS SCHEME_COUNT
    FROM Combined
    GROUP BY ImportId, PRAN, DATA_TIER
)

SELECT
    c.ImportId,
    c.PRAN,
    c.Id,
    c.DATA_TIER,
    c.STATEMENT_TO_DATE,
    c.SCHEME_NAME,
    c.TOTAL_CONTRIBUTION,
    c.TOTAL_UNITS,
    c.LATEST_NAV,
    c.NAV_DATE,
    c.VALUE_AT_NAV,
    c.UNREALIZED_GAIN_LOSS,
    TRY_CAST(p.[SCHEME_PERCENTAGE] AS decimal(20, 4)) AS ALLOCATION,
    p.[SCHEME_NO] AS SCHEME_NO,
    sc.SCHEME_COUNT,
    c.SCHEME_SOURCE,
    ROW_NUMBER() OVER
    (
        PARTITION BY c.ImportId, c.PRAN, c.DATA_TIER
        ORDER BY
            CASE
                WHEN TRY_CAST(REPLACE(p.[SCHEME_NO], 'Scheme', '') AS int) IS NULL THEN 999
                ELSE TRY_CAST(REPLACE(p.[SCHEME_NO], 'Scheme', '') AS int)
            END,
            c.SCHEME_NAME
    ) AS ROW_NO

FROM Combined c

LEFT JOIN dbo.SCHEME_PREF_DTLS p
    ON p.ImportId = c.ImportId
   AND TRY_CAST(p.[PRAN] AS bigint) = c.PRAN
   AND UPPER(LTRIM(RTRIM(p.[TIER_TYPE]))) = c.DATA_TIER
   AND LTRIM(RTRIM(p.[SCHEME_NAME])) = LTRIM(RTRIM(c.SCHEME_NAME))

LEFT JOIN SchemeCount sc
    ON sc.ImportId = c.ImportId
   AND sc.PRAN = c.PRAN
   AND sc.DATA_TIER = c.DATA_TIER;

GO
/****** Object:  UserDefinedFunction [dbo].[ufn_StateT2SubscriberUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   FUNCTION [dbo].[ufn_StateT2SubscriberUniverse]
(
    @ImportId bigint
)
RETURNS TABLE
AS
RETURN
WITH T1Master AS
(
    SELECT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER1_STATUS, ''))), '') IS NOT NULL
),
T2Master AS
(
    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.PRAN_MASTER
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND NULLIF(LTRIM(RTRIM(ISNULL(TIER2_STATUS, ''))), '') IS NOT NULL
),
ShiftedSubscriber AS
(
    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.CHANGE_SUBSCRIBER_DTLS
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE_FLAG, '')))) = 'T2'
      AND UPPER(LTRIM(RTRIM(ISNULL(CHANGE_TYPE_DES, '')))) IN
          ('INTER SECTOR SHIFTING', 'SUBSCRIBER SHIFTING', 'SUBSCRIBER SHIFT')
),
PositiveXirr AS
(
    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.TOTAL_INV_DTLS_BLOCK2
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND UPPER(LTRIM(RTRIM(ISNULL(TIER_TYPE, '')))) = 'T2'
      AND TRY_CONVERT(decimal(18,6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0

    UNION

    SELECT DISTINCT
        ImportId,
        TRY_CAST(PRAN AS bigint) AS PRAN
    FROM dbo.LEGACY_TOT_INST_DTLS_BLK2
    WHERE ImportId = @ImportId
      AND TRY_CAST(PRAN AS bigint) IS NOT NULL
      AND TRY_CONVERT(decimal(18,6), REPLACE(RETURN_ON_INVESTMENT_XIRR, ',', '')) > 0
)
SELECT
    m.ImportId,
    m.PRAN,
    ROW_NUMBER() OVER (ORDER BY m.PRAN) AS RowNo
FROM T2Master m
INNER JOIN ShiftedSubscriber s
    ON s.ImportId = m.ImportId
   AND s.PRAN = m.PRAN
INNER JOIN PositiveXirr x
    ON x.ImportId = m.ImportId
   AND x.PRAN = m.PRAN
LEFT JOIN T1Master t1
    ON t1.ImportId = m.ImportId
   AND t1.PRAN = m.PRAN
LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = m.PRAN
WHERE e.Id IS NULL
  AND t1.PRAN IS NULL;
GO
/****** Object:  View [dbo].[vw_State_T1NonSubscriberUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   vw_State_T1NonSubscriberUniverse
   ============================================================ */
CREATE   VIEW [dbo].[vw_State_T1NonSubscriberUniverse]
AS
SELECT
    t1.ImportId,
    CAST(t1.[SUBSCRIBER_CORR_PIN_CODE] AS VARCHAR(20))
        + CAST(t1.PRAN_BI AS VARCHAR(20))
        + 'T1' AS SID,

    -- Image Path
    'QR Codes\'
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '')
      AS NVARCHAR(10)
    )
    + '.png' AS ImagePath,

    -- PRAN + Classification
    t1.PRAN_BI AS PRAN,
    t1.PRAN_BI AS Id,
    t1.PRAN_BI AS PRAN_BI,
    pc.PRAN_TYPE AS [PRAN Classification],

    -- Status Fields
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    -- Virtual Accounts
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],

    -- Dates & Choice
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''),
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    -- Name
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

    CONCAT_WS(CHAR(13) + CHAR(10),

        -- Line 1
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')),
        ''),

        -- Line 2
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')),
        ''),

        -- Line 3
        NULLIF(
            COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
                     NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')),
        ''),

        -- Road + Landmark
        NULLIF(
            CONCAT_WS(', ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
                         NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),
                COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
                         NULLIF(LTRIM(RTRIM(t2.LANDMARK)), ''))
            ),
        ''),

        -- City + State
        NULLIF(
            CONCAT_WS(', ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''))
            ),
        ''),

        -- PIN + Country
        NULLIF(
            CONCAT_WS(' - ',
                COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
                         NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), '')),
                COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                         t2.SUBSCRIBER_CORR_PIN_CODE)
            ),
        '')

    ) AS Address,

    -- Contact & Office Details (per-tier; t1=T1 row, t2=T2 row)
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],

    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No T1],
    NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '') AS [DDO Reg No T2],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name T1],
    NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '') AS [DDO Office Name T2],
    t1.PAO_REG_NO AS [PAO Reg. No T1],
    t2.PAO_REG_NO AS [PAO Reg. No T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '') AS [PAO Name T2],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status T1],
    NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '') AS [IFA Status T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '') AS [pao_gov_type T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '') AS [pao_type T2],
    t1.GENERATION_DATE AS [Generation Date T1],
    t2.GENERATION_DATE AS [Generation Date T2],
    NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), '') AS [Investment Choice T1],
    NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '') AS [Investment Choice T2],
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name],
    t1.PAO_REG_NO AS [PAO Reg. No],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type],

    -- Language & Hindi
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''),
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],

    -- Contact
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''),
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],

    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1

LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND t2.PRAN_BI  = t1.PRAN_BI
   AND t2.NORM_TIER_TYPE = N'T2'

LEFT JOIN dbo.vw_PRAN_CLASSIFICATION pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN_BI  = t1.PRAN_BI

LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = t1.PRAN_BI

WHERE t1.PRAN_BI IS NOT NULL
  AND t1.NORM_TIER_TYPE = N'T1'
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND pc.PRAN_TYPE = 'NON_SUBSCRIBER';
GO
/****** Object:  View [dbo].[vw_State_T1SchemeUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO





CREATE VIEW [dbo].[vw_State_T1SchemeUniverse]
AS
SELECT
    t1.ImportId,
    CAST(t1.[SUBSCRIBER_CORR_PIN_CODE] AS VARCHAR(20)) + CAST(TRY_CAST(t1.PRAN AS BIGINT) AS VARCHAR(20)) + 'T1' AS SID,

    -- ✅ Image Path
    'QR Codes\' 
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '') 
      AS NVARCHAR(10)
    ) 
    + '.png' AS ImagePath,

    -- ✅ PRAN + Classification
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    TRY_CAST(t1.PRAN AS bigint) AS Id,
    pc.PRAN_TYPE AS [PRAN Classification],

    -- ✅ Status Fields
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    -- ✅ Virtual Accounts
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],

    -- ✅ Dates & Choice
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), 
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    -- ✅ Name
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

    -- ✅ Address (Formatted)
    CONCAT_WS(CHAR(13) + CHAR(10),

    -- Line 1
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')),

    -- Line 2
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')),

    -- Line 3
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')),

    -- Road / Street
    COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
             NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),

    -- Landmark
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
             NULLIF(LTRIM(RTRIM(t2.LANDMARK)), '')),

    -- Line 4 (City / District etc.)
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),

    -- State + PIN (combined)
    CONCAT(
        COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 ''),
        ' - ',
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '')
    ),

    -- Country
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), ''))

) AS Address,

    -- ✅ Contact & Office Details (per-tier; t1=T1 row, t2=T2 row)
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],

    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No T1],
    NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '') AS [DDO Reg No T2],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name T1],
    NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '') AS [DDO Office Name T2],
    t1.PAO_REG_NO AS [PAO Reg. No T1],
    t2.PAO_REG_NO AS [PAO Reg. No T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '') AS [PAO Name T2],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status T1],
    NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '') AS [IFA Status T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '') AS [pao_gov_type T2],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type T1],
    NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '') AS [pao_type T2],
    t1.GENERATION_DATE AS [Generation Date T1],
    t2.GENERATION_DATE AS [Generation Date T2],
    NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), '') AS [Investment Choice T1],
    NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '') AS [Investment Choice T2],
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name],
    t1.PAO_REG_NO AS [PAO Reg. No],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type],

    -- ✅ Language & Hindi Names
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), 
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],

    -- ✅ Contact
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), 
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],

    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1

LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND t2.NORM_TIER_TYPE = N'T2'

-- ✅ PRAN Classification JOIN
LEFT JOIN dbo.vw_PRAN_CLASSIFICATION pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN = TRY_CAST(t1.PRAN AS BIGINT)
   

LEFT JOIN dbo.ExcludedPRAN e
    ON e.Id = TRY_CAST(t1.PRAN AS bigint)

WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND t1.NORM_TIER_TYPE = N'T1'
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER1_STATUS, ''))), '') IS NOT NULL
  AND e.Id IS NULL
  AND pc.PRAN_TYPE = 'SCHEME';
GO
/****** Object:  Table [dbo].[State_GlobalSortIndex]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[State_GlobalSortIndex](
	[ImportId] [bigint] NOT NULL,
	[TierNo] [tinyint] NOT NULL,
	[Category] [varchar](20) NOT NULL,
	[RowNo] [int] NOT NULL,
	[PRAN] [bigint] NOT NULL,
	[RW] [int] NULL,
	[SID] [bigint] NULL,
	[CreatedAtUtc] [datetime2](3) NOT NULL,
	[RefreshedAtUtc] [datetime2](3) NOT NULL,
 CONSTRAINT [PK_State_GlobalSortIndex] PRIMARY KEY CLUSTERED 
(
	[ImportId] ASC,
	[TierNo] ASC,
	[Category] ASC,
	[RowNo] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY],
 CONSTRAINT [UQ_State_GlobalSortIndex_PRAN] UNIQUE NONCLUSTERED 
(
	[ImportId] ASC,
	[TierNo] ASC,
	[Category] ASC,
	[PRAN] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  UserDefinedFunction [dbo].[tvf_StateT1PransInRowWindow]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   FUNCTION [dbo].[tvf_StateT1PransInRowWindow] (
    @ImportId bigint,
    @TierNo tinyint,
    @Category varchar(20),
    @StartRow int,
    @EndRow int
)
RETURNS TABLE
AS
RETURN
(
    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex AS s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = @TierNo
      AND s.Category = @Category
      AND s.RowNo BETWEEN @StartRow AND @EndRow
);
GO
/****** Object:  View [dbo].[vw_State_T2NonSubscriberUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO








CREATE VIEW [dbo].[vw_State_T2NonSubscriberUniverse]
AS
SELECT
    t1.ImportId,

    -- ✅ Image Path
    'QR Codes\' 
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '') 
      AS NVARCHAR(10)
    ) 
    + '.png' AS ImagePath,

    -- ✅ PRAN + Classification
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    TRY_CAST(t1.PRAN AS bigint) AS Id,
    pc.PRAN_TYPE AS [PRAN Classification],

    -- ✅ Status Fields
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    -- ✅ Virtual Accounts
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],

    -- ✅ Dates & Choice
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), 
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    -- ✅ Name
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

    -- ✅ Address (Formatted)
   -- ✅ Address (Formatted)
    CONCAT_WS(CHAR(13) + CHAR(10),

    -- Line 1
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')),

    -- Line 2
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')),

    -- Line 3
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')),

    -- Road / Street
    COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
             NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),

    -- Landmark
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
             NULLIF(LTRIM(RTRIM(t2.LANDMARK)), '')),

    -- Line 4 (City / District etc.)
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),

    -- State + PIN (combined)
    CONCAT(
        COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 ''),
        ' - ',
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '')
    ),

    -- Country
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), ''))

) AS Address,

    -- ✅ Contact & Office Details (per-tier; do not COALESCE T2 over T1 for reports)
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],

    NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '') AS [DDO Reg No T1],
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No T2],
    NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '') AS [DDO Office Name T1],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name T2],
    t2.PAO_REG_NO AS [PAO Reg. No T1],
    t1.PAO_REG_NO AS [PAO Reg. No T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '') AS [PAO Name T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name T2],
    NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '') AS [IFA Status T1],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '') AS [pao_gov_type T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '') AS [pao_type T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type T2],
    t2.GENERATION_DATE AS [Generation Date T1],
    t1.GENERATION_DATE AS [Generation Date T2],
    NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '') AS [Investment Choice T1],
    NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), '') AS [Investment Choice T2],

    -- Legacy single column = T2 profile (anchor row) — prefer SP pivot for Crystal T1/T2 blocks
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name],
    t1.PAO_REG_NO AS [PAO Reg. No],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type],

    -- ✅ Language & Hindi Names
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), 
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],

    -- ✅ Contact
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), 
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],

    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1

LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND t2.NORM_TIER_TYPE = N'T1'

-- ✅ PRAN Classification JOIN
LEFT JOIN dbo.vw_PRAN_CLASSIFICATION_T2 pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN = TRY_CAST(t1.PRAN AS BIGINT)
   

LEFT JOIN dbo.ExcludedPRAN e
    ON e.PRAN = TRY_CAST(t1.PRAN AS bigint)

WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND t1.NORM_TIER_TYPE = N'T2'
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER2_STATUS, ''))), '') IS NOT NULL
  AND e.PRAN IS NULL
  AND pc.PRAN_TYPE = 'NON_SUBSCRIBER';
GO
/****** Object:  View [dbo].[vw_State_T2SchemeUniverse]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO







CREATE VIEW [dbo].[vw_State_T2SchemeUniverse]
AS
SELECT
    t1.ImportId,

    -- ✅ Image Path
    'QR Codes\' 
    + CAST(
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '') 
      AS NVARCHAR(10)
    ) 
    + '.png' AS ImagePath,

    -- ✅ PRAN + Classification
    TRY_CAST(t1.PRAN AS bigint) AS PRAN,
    TRY_CAST(t1.PRAN AS bigint) AS Id,
    pc.PRAN_TYPE AS [PRAN Classification],

    -- ✅ Status Fields
    t1.TIER1_STATUS AS [Tier-1 Status],
    COALESCE(t2.TIER2_STATUS, t1.TIER2_STATUS) AS [Tier-2 Status],
    COALESCE(t2.TIER2_TAX_SAVER_STATUS, t1.TIER2_TAX_SAVER_STATUS) AS [Tier-2 Tax Saver Status],
    COALESCE(t1.UPS_STATUS, t2.UPS_STATUS) AS [UPS Status],

    -- ✅ Virtual Accounts
    t1.TIER1_VIRTUAL_ACCOUNT_STATUS AS [Tier-1 Virtual Account status],
    COALESCE(t2.TIER2_VIRTUAL_ACCOUNT_STATUS, t1.TIER2_VIRTUAL_ACCOUNT_STATUS) AS [Tier-2 Virtual Account status],

    -- ✅ Dates & Choice
    COALESCE(t1.GENERATION_DATE, t2.GENERATION_DATE) AS [Generation Date],
    COALESCE(NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), ''), 
             NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '')) AS [Investment Choice],

    -- ✅ Name
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_FIRST_NAME)), '')) AS [Subscriber First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_MIDDLE_NAME)), '')) AS [Subscriber Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_LAST_NAME)), '')) AS [Subscriber Last Name],

    -- ✅ Address (Formatted)
   -- ✅ Address (Formatted)
    CONCAT_WS(CHAR(13) + CHAR(10),

    -- Line 1
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN1)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN1)), '')),

    -- Line 2
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN2)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN2)), '')),

    -- Line 3
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN3)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN3)), '')),

    -- Road / Street
    COALESCE(NULLIF(LTRIM(RTRIM(t1.ROAD_STREET_NO)), ''),
             NULLIF(LTRIM(RTRIM(t2.ROAD_STREET_NO)), '')),

    -- Landmark
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANDMARK)), ''),
             NULLIF(LTRIM(RTRIM(t2.LANDMARK)), '')),

    -- Line 4 (City / District etc.)
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_ADDR_LN4)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_ADDR_LN4)), '')),

    -- State + PIN (combined)
    CONCAT(
        COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_STATE_CODE)), ''),
                 ''),
        ' - ',
        COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE,
                 t2.SUBSCRIBER_CORR_PIN_CODE,
                 '')
    ),

    -- Country
    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_CORR_COUNTRY_CODE)), ''),
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_CORR_COUNTRY_CODE)), ''))

) AS Address,

    -- ✅ Contact & Office Details (per-tier; do not COALESCE T2 over T1 for reports)
    COALESCE(t1.SUBSCRIBER_CORR_PIN_CODE, t2.SUBSCRIBER_CORR_PIN_CODE) AS [Subscriber Correspondence PIN Code],

    NULLIF(LTRIM(RTRIM(t2.DDO_REG_NO)), '') AS [DDO Reg No T1],
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No T2],
    NULLIF(LTRIM(RTRIM(t2.DDO_OFFICE_NAME)), '') AS [DDO Office Name T1],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name T2],
    t2.PAO_REG_NO AS [PAO Reg. No T1],
    t1.PAO_REG_NO AS [PAO Reg. No T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_NAME)), '') AS [PAO Name T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name T2],
    NULLIF(LTRIM(RTRIM(t2.IFA_STATUS)), '') AS [IFA Status T1],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_GOV_TYPE)), '') AS [pao_gov_type T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type T2],
    NULLIF(LTRIM(RTRIM(t2.PAO_TYPE)), '') AS [pao_type T1],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type T2],
    t2.GENERATION_DATE AS [Generation Date T1],
    t1.GENERATION_DATE AS [Generation Date T2],
    NULLIF(LTRIM(RTRIM(t2.INVESTMENT_CHOICE)), '') AS [Investment Choice T1],
    NULLIF(LTRIM(RTRIM(t1.INVESTMENT_CHOICE)), '') AS [Investment Choice T2],

    -- Legacy single column = T2 profile (anchor row) — prefer SP pivot for Crystal T1/T2 blocks
    NULLIF(LTRIM(RTRIM(t1.DDO_REG_NO)), '') AS [DDO Reg No],
    NULLIF(LTRIM(RTRIM(t1.DDO_OFFICE_NAME)), '') AS [DDO Office Name],
    t1.PAO_REG_NO AS [PAO Reg. No],
    NULLIF(LTRIM(RTRIM(t1.PAO_NAME)), '') AS [PAO Name],
    NULLIF(LTRIM(RTRIM(t1.IFA_STATUS)), '') AS [IFA Status],
    NULLIF(LTRIM(RTRIM(t1.PAO_GOV_TYPE)), '') AS [pao_gov_type],
    NULLIF(LTRIM(RTRIM(t1.PAO_TYPE)), '') AS [pao_type],

    -- ✅ Language & Hindi Names
    COALESCE(NULLIF(LTRIM(RTRIM(t1.LANGUAGE_FLAG)), ''), 
             NULLIF(LTRIM(RTRIM(t2.LANGUAGE_FLAG)), '')) AS [Language Flag],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_FIRST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_FIRST_NAME)), '')) AS [Subscriber Hindi First Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_MIDDLE_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_MIDDLE_NAME)), '')) AS [Subscriber Hindi Middle Name],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.SUBSCRIBER_HINDI_LAST_NAME)), ''), 
             NULLIF(LTRIM(RTRIM(t2.SUBSCRIBER_HINDI_LAST_NAME)), '')) AS [Subscriber Hindi Last Name],

    -- ✅ Contact
    COALESCE(t1.MOBILE_NUMBER, t2.MOBILE_NUMBER) AS [Subscriber Mobile Number],

    COALESCE(NULLIF(LTRIM(RTRIM(t1.EMAIL_ID)), ''), 
             NULLIF(LTRIM(RTRIM(t2.EMAIL_ID)), '')) AS [Subscriber e-mail ID],

    COALESCE(t1.DOB, t2.DOB) AS [DOB]

FROM dbo.PRAN_MASTER t1

LEFT JOIN dbo.PRAN_MASTER t2
    ON t2.ImportId = t1.ImportId
   AND TRY_CAST(t2.PRAN AS bigint) = TRY_CAST(t1.PRAN AS bigint)
   AND t2.NORM_TIER_TYPE = N'T1'

-- ✅ PRAN Classification JOIN
LEFT JOIN dbo.vw_PRAN_CLASSIFICATION_T2 pc
    ON pc.ImportId = t1.ImportId
   AND pc.PRAN = TRY_CAST(t1.PRAN AS BIGINT)
   

LEFT JOIN dbo.ExcludedPRAN e
    ON e.PRAN = TRY_CAST(t1.PRAN AS bigint)

WHERE TRY_CAST(t1.PRAN AS bigint) IS NOT NULL
  AND t1.NORM_TIER_TYPE = N'T2'
  AND NULLIF(LTRIM(RTRIM(ISNULL(t1.TIER2_STATUS, ''))), '') IS NOT NULL
  AND e.PRAN IS NULL
  AND pc.PRAN_TYPE = 'SCHEME';
GO
/****** Object:  Table [dbo].[AMT_OPEN_BAL]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[AMT_OPEN_BAL](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[FROM_DATE] [date] NULL,
	[NARRATION] [varchar](150) NULL,
	[TOTAL_CONTRIBUTION] [decimal](22, 2) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[DDO_MASTER]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[DDO_MASTER](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[DDO_REG_NO] [varchar](10) NULL,
	[DDO_OFFICE_NAME] [varchar](75) NULL,
	[DDO_ADDR_LN1] [varchar](30) NULL,
	[DDO_ADDR_LN2] [varchar](30) NULL,
	[DDO_ADDR_LN3] [varchar](30) NULL,
	[DDO_ADDR_LN4] [varchar](30) NULL,
	[DDO_PIN_CD] [numeric](8, 0) NULL,
	[DDO_STATE_CODE] [varchar](30) NULL,
	[DDO_COUNTRY_CODE] [varchar](30) NULL,
	[PAO_REG_NO] [varchar](8) NULL,
	[PAO_OFFICE_NAME] [varchar](75) NULL,
	[PAO_ADDR_LN1] [varchar](30) NULL,
	[PAO_ADDR_LN2] [varchar](30) NULL,
	[PAO_ADDR_LN3] [varchar](30) NULL,
	[PAO_ADDR_LN4] [varchar](30) NULL,
	[PAO_PIN_CD] [numeric](8, 0) NULL,
	[PAO_STATE_CODE] [varchar](30) NULL,
	[PAO_COUNTRY_CODE] [varchar](30) NULL,
	[PRAO_REG_NO] [varchar](10) NULL,
	[PRAO_NAME] [varchar](75) NULL,
	[ImportId] [bigint] NOT NULL,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[FileHistory]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[FileHistory](
	[FileHistoryId] [bigint] IDENTITY(1,1) NOT NULL,
	[ImportId] [bigint] NULL,
	[FileName] [varchar](300) NULL,
	[FilePath] [varchar](1000) NULL,
	[RecordsImported] [int] NULL,
	[Status] [varchar](20) NULL,
	[CreatedOn] [datetime2](7) NULL,
PRIMARY KEY CLUSTERED 
(
	[FileHistoryId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[FilesHistory]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[FilesHistory](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[fkIHId] [bigint] NOT NULL,
	[FileName] [nvarchar](260) NOT NULL,
	[CreationDate] [datetime] NULL,
	[FileSize] [bigint] NULL,
	[FileHash] [varbinary](32) NULL,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[ImportedFiles]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ImportedFiles](
	[Id] [int] IDENTITY(1,1) NOT NULL,
	[FileName] [varchar](200) NULL,
	[ImportId] [bigint] NULL,
	[ImportedOn] [datetime] NULL,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[ImportHistory]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[ImportHistory](
	[ImportId] [bigint] IDENTITY(1,1) NOT NULL,
	[ImportStarted] [datetime2](7) NOT NULL,
	[ImportCompleted] [datetime2](7) NULL,
	[Status] [varchar](20) NULL,
	[TotalFiles] [int] NULL,
	[TotalRecords] [int] NULL,
	[Remarks] [varchar](500) NULL,
PRIMARY KEY CLUSTERED 
(
	[ImportId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[INV_REDEM_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[INV_REDEM_DTLS](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TRANS_DATE] [date] NULL,
	[PARTICULARS] [varchar](200) NULL,
	[EMPLOYEE_CONTRIBUTION] [decimal](22, 2) NULL,
	[EMPLOYER_CONTRIBUTION] [decimal](22, 2) NULL,
	[TOTAL_AMOUNT] [decimal](22, 2) NULL,
	[UPLOADED_PROCESSED_BY] [varchar](150) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[INVESTMENT_DETAILS_BLOCK1]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[INVESTMENT_DETAILS_BLOCK1](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[STATEMENT_TO_DATE] [date] NULL,
	[TOTAL_CONTRIBUTION] [decimal](22, 2) NULL,
	[NO_OF_CONTRIBUTION] [numeric](9, 0) NULL,
	[TOTAL_WITHDRAWAL] [decimal](22, 2) NULL,
	[CURRENT_VALUATION] [decimal](22, 2) NULL,
	[GAIN_LOSS] [decimal](22, 2) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[WITHDRAWAL_DEDUCTION_UNITS] [decimal](22, 2) NULL,
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI]  AS (CONVERT([bigint],[PRAN])) PERSISTED NOT NULL,
	[NORM_TIER_TYPE]  AS (CONVERT([varchar](8),upper(ltrim(rtrim([TIER_TYPE]))))) PERSISTED,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[PRAN_MASTER_VAS_BACKUP_20260503_Import77]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[PRAN_MASTER_VAS_BACKUP_20260503_Import77](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[TIER1_STATUS] [varchar](max) NULL,
	[TIER2_STATUS] [varchar](max) NULL,
	[TIER2_TAX_SAVER_STATUS] [varchar](max) NULL,
	[UPS_STATUS] [varchar](max) NULL,
	[GENERATION_DATE] [date] NULL,
	[INVESTMENT_CHOICE] [varchar](200) NULL,
	[SUBSCRIBER_FIRST_NAME] [varchar](100) NULL,
	[SUBSCRIBER_MIDDLE_NAME] [varchar](100) NULL,
	[SUBSCRIBER_LAST_NAME] [varchar](100) NULL,
	[SUBSCRIBER_CORR_ADDR_LN1] [varchar](200) NULL,
	[SUBSCRIBER_CORR_ADDR_LN2] [varchar](200) NULL,
	[SUBSCRIBER_CORR_ADDR_LN3] [varchar](200) NULL,
	[ROAD_STREET_NO] [varchar](100) NULL,
	[LANDMARK] [varchar](100) NULL,
	[SUBSCRIBER_CORR_ADDR_LN4] [varchar](200) NULL,
	[SUBSCRIBER_CORR_PIN_CODE] [numeric](8, 0) NULL,
	[SUBSCRIBER_CORR_STATE_CODE] [varchar](100) NULL,
	[SUBSCRIBER_CORR_COUNTRY_CODE] [varchar](100) NULL,
	[DDO_REG_NO] [varchar](20) NULL,
	[DDO_OFFICE_NAME] [varchar](200) NULL,
	[PAO_REG_NO] [numeric](10, 0) NULL,
	[PAO_NAME] [varchar](200) NULL,
	[IFA_STATUS] [varchar](10) NULL,
	[PAO_GOV_TYPE] [varchar](10) NULL,
	[PAO_TYPE] [varchar](10) NULL,
	[LANGUAGE_FLAG] [varchar](10) NULL,
	[SUBSCRIBER_HINDI_FIRST_NAME] [varchar](200) NULL,
	[SUBSCRIBER_HINDI_MIDDLE_NAME] [varchar](200) NULL,
	[SUBSCRIBER_HINDI_LAST_NAME] [varchar](200) NULL,
	[MOBILE_NUMBER] [numeric](14, 0) NULL,
	[EMAIL_ID] [varchar](200) NULL,
	[DOB] [date] NULL,
	[TIER1_VIRTUAL_ACCOUNT_STATUS] [varchar](max) NULL,
	[TIER2_VIRTUAL_ACCOUNT_STATUS] [varchar](max) NULL,
	[ImportId] [bigint] NOT NULL
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[State_T1NonSub_NomineeSnapshot]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[State_T1NonSub_NomineeSnapshot](
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI] [bigint] NOT NULL,
	[NOMINEE_ROW] [int] NOT NULL,
	[DATA_TIER] [varchar](8) NOT NULL,
	[NOMINEE_NAME] [varchar](175) NULL,
	[NOMINEE_PERCENTAGE] [decimal](9, 2) NULL,
 CONSTRAINT [PK_State_T1NonSub_NomineeSnapshot] PRIMARY KEY CLUSTERED 
(
	[ImportId] ASC,
	[PRAN_BI] ASC,
	[NOMINEE_ROW] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[State_T1NonSub_SchemeSnapshot]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[State_T1NonSub_SchemeSnapshot](
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI] [bigint] NOT NULL,
	[DATA_TIER] [varchar](8) NOT NULL,
	[STATEMENT_TO_DATE] [date] NULL,
	[SCHEME_NAME] [varchar](120) NOT NULL,
	[TOTAL_CONTRIBUTION] [decimal](22, 2) NULL,
	[TOTAL_UNITS] [decimal](20, 4) NULL,
	[LATEST_NAV] [decimal](18, 4) NULL,
	[NAV_DATE] [date] NULL,
	[VALUE_AT_NAV] [decimal](22, 2) NULL,
	[UNREALIZED_GAIN_LOSS] [decimal](22, 2) NULL,
	[ALLOCATION] [decimal](20, 4) NULL,
	[SCHEME_NO] [varchar](75) NULL,
	[SCHEME_COUNT] [int] NULL,
	[SCHEME_SOURCE] [varchar](7) NOT NULL,
	[ROW_NO] [int] NULL,
	[rn] [bigint] NULL,
 CONSTRAINT [PK_State_T1NonSub_SchemeSnapshot] PRIMARY KEY CLUSTERED 
(
	[ImportId] ASC,
	[PRAN_BI] ASC,
	[DATA_TIER] ASC,
	[SCHEME_NAME] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[State_T1NonSub_StatementFySnapshot]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[State_T1NonSub_StatementFySnapshot](
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI] [bigint] NOT NULL,
	[DATA_TIER] [varchar](8) NOT NULL,
	[MIN_TXN_DATE] [date] NULL,
	[MAX_TXN_DATE] [date] NULL,
 CONSTRAINT [PK_State_T1NonSub_StatementFySnapshot] PRIMARY KEY CLUSTERED 
(
	[ImportId] ASC,
	[PRAN_BI] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[State_T1NonSub_UniverseSnapshot]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[State_T1NonSub_UniverseSnapshot](
	[ImportId] [bigint] NOT NULL,
	[PRAN_BI] [bigint] NOT NULL,
	[SID] [varchar](64) NOT NULL,
	[ImagePath] [nvarchar](80) NULL,
	[PRAN Classification] [varchar](32) NULL,
	[Tier-1 Status] [varchar](64) NULL,
	[Tier-2 Status] [varchar](64) NULL,
	[Tier-2 Tax Saver Status] [varchar](64) NULL,
	[UPS Status] [varchar](64) NULL,
	[Tier-1 Virtual Account status] [varchar](64) NULL,
	[Tier-2 Virtual Account status] [varchar](64) NULL,
	[Generation Date] [date] NULL,
	[Investment Choice] [varchar](200) NULL,
	[Subscriber First Name] [varchar](100) NULL,
	[Subscriber Middle Name] [varchar](100) NULL,
	[Subscriber Last Name] [varchar](100) NULL,
	[Address] [varchar](max) NULL,
	[Subscriber Correspondence PIN Code] [numeric](8, 0) NULL,
	[DDO Reg No] [varchar](20) NULL,
	[DDO Office Name] [varchar](200) NULL,
	[PAO Reg. No] [numeric](10, 0) NULL,
	[PAO Name] [varchar](200) NULL,
	[IFA Status] [varchar](10) NULL,
	[pao_gov_type] [varchar](10) NULL,
	[pao_type] [varchar](10) NULL,
	[Language Flag] [varchar](10) NULL,
	[Subscriber Hindi First Name] [varchar](200) NULL,
	[Subscriber Hindi Middle Name] [varchar](200) NULL,
	[Subscriber Hindi Last Name] [varchar](200) NULL,
	[Subscriber Mobile Number] [numeric](14, 0) NULL,
	[Subscriber e-mail ID] [varchar](200) NULL,
	[DOB] [date] NULL,
 CONSTRAINT [PK_State_T1NonSub_UniverseSnapshot] PRIMARY KEY CLUSTERED 
(
	[ImportId] ASC,
	[PRAN_BI] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_AMT_OPEN_BAL]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_AMT_OPEN_BAL](
	[PRAN] [varchar](12) NULL,
	[FROM_DATE] [varchar](20) NULL,
	[NARRATION] [varchar](150) NULL,
	[TOTAL_CONTRIBUTION] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_CHANGE_SUBSCRIBER_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_CHANGE_SUBSCRIBER_DTLS](
	[PRAN] [varchar](12) NULL,
	[TIER_TYPE_FLAG] [varchar](2) NULL,
	[CHANGE_DATE] [varchar](20) NULL,
	[CHANGE_TYPE_DES] [varchar](1500) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_DDO_MASTER]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_DDO_MASTER](
	[DDO_REG_NO] [varchar](10) NULL,
	[DDO_OFFICE_NAME] [varchar](75) NULL,
	[DDO_ADDR_LN1] [varchar](30) NULL,
	[DDO_ADDR_LN2] [varchar](30) NULL,
	[DDO_ADDR_LN3] [varchar](30) NULL,
	[DDO_ADDR_LN4] [varchar](30) NULL,
	[DDO_PIN_CD] [varchar](20) NULL,
	[DDO_STATE_CODE] [varchar](30) NULL,
	[DDO_COUNTRY_CODE] [varchar](30) NULL,
	[PAO_REG_NO] [varchar](8) NULL,
	[PAO_OFFICE_NAME] [varchar](75) NULL,
	[PAO_ADDR_LN1] [varchar](30) NULL,
	[PAO_ADDR_LN2] [varchar](30) NULL,
	[PAO_ADDR_LN3] [varchar](30) NULL,
	[PAO_ADDR_LN4] [varchar](30) NULL,
	[PAO_PIN_CD] [varchar](20) NULL,
	[PAO_STATE_CODE] [varchar](30) NULL,
	[PAO_COUNTRY_CODE] [varchar](30) NULL,
	[PRAO_REG_NO] [varchar](10) NULL,
	[PRAO_NAME] [varchar](75) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_INV_REDEM_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_INV_REDEM_DTLS](
	[PRAN] [varchar](12) NULL,
	[TRANS_DATE] [varchar](20) NULL,
	[PARTICULARS] [varchar](200) NULL,
	[EMPLOYEE_CONTRIBUTION] [varchar](50) NULL,
	[EMPLOYER_CONTRIBUTION] [varchar](50) NULL,
	[TOTAL_AMOUNT] [varchar](50) NULL,
	[UPLOADED_PROCESSED_BY] [varchar](150) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_INVESTMENT_DETAILS_BLOCK1]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_INVESTMENT_DETAILS_BLOCK1](
	[PRAN] [varchar](50) NULL,
	[STATEMENT_TO_DATE] [varchar](500) NULL,
	[TOTAL_CONTRIBUTION] [varchar](500) NULL,
	[NO_OF_CONTRIBUTION] [varchar](500) NULL,
	[TOTAL_WITHDRAWAL] [varchar](500) NULL,
	[CURRENT_VALUATION] [varchar](500) NULL,
	[GAIN_LOSS] [varchar](500) NULL,
	[TIER_TYPE] [varchar](10) NULL,
	[WITHDRAWAL_DEDUCTION_UNITS] [varchar](500) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_INVESTMENT_DETAILS_BLOCK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_INVESTMENT_DETAILS_BLOCK2](
	[PRAN] [varchar](12) NULL,
	[STATEMENT_TO_DATE] [varchar](20) NULL,
	[PFM_SCHEME] [varchar](120) NULL,
	[TOTAL_CONTRIBUTION] [varchar](50) NULL,
	[TOTAL_UNITS] [varchar](50) NULL,
	[LATEST_NAV] [varchar](50) NULL,
	[NAV_DATE] [varchar](20) NULL,
	[VALUE_AT_NAV] [varchar](50) NULL,
	[UNREALIZED_GAIN_LOSS] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_LEGACY_INVST_DTLS_BLK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_LEGACY_INVST_DTLS_BLK2](
	[PRAN] [varchar](12) NULL,
	[STATEMENT_TO_DATE] [varchar](20) NULL,
	[PFM_SCHEME] [varchar](120) NULL,
	[TOTAL_CONTRIBUTION] [varchar](50) NULL,
	[TOTAL_UNITS] [varchar](50) NULL,
	[LATEST_NAV] [varchar](50) NULL,
	[NAV_DATE] [varchar](20) NULL,
	[VALUE_AT_NAV] [varchar](50) NULL,
	[UNREALIZED_GAIN_LOSS] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_LEGACY_TOT_INST_DTLS_BLK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_LEGACY_TOT_INST_DTLS_BLK2](
	[PRAN] [varchar](12) NULL,
	[COST_OF_INVESTMENT] [varchar](50) NULL,
	[VALUE_AT_NAV] [varchar](50) NULL,
	[UNREALIZED_GAIN_LOSS] [varchar](50) NULL,
	[RETURN_ON_INVESTMENT_XIRR] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[NO_OF_CONTRIBUTION_LAST_FY] [varchar](20) NULL,
	[FINANCIAL_YEAR_XIRR] [varchar](50) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_LEGACY_TOT_TXN_DTLS_PART2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_LEGACY_TOT_TXN_DTLS_PART2](
	[PRAN] [varchar](12) NULL,
	[TRANSACTION_BLOCK_COUNT] [varchar](20) NULL,
	[NUMBER_OF_SCHEMES] [varchar](20) NULL,
	[CLOSING_BALANCE] [varchar](100) NULL,
	[SCHEME_NAME_1] [varchar](75) NULL,
	[SCHEME_UNITS_1] [varchar](50) NULL,
	[SCHEME_AMOUNT_1] [varchar](50) NULL,
	[FILLER_1] [varchar](50) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[FILLER_5] [varchar](50) NULL,
	[FILLER_6] [varchar](50) NULL,
	[FILLER_7] [varchar](50) NULL,
	[FILLER_8] [varchar](50) NULL,
	[FILLER_9] [varchar](50) NULL,
	[STATEMENT_DATE] [varchar](20) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_LEGACY_TXN_DTLS_PART]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_LEGACY_TXN_DTLS_PART](
	[PRAN] [varchar](12) NULL,
	[TRANSACTION_BLOCK_COUNT] [varchar](20) NULL,
	[NUMBER_OF_SCHEMES] [varchar](20) NULL,
	[TRANS_DATE] [varchar](20) NULL,
	[PARTICULARS] [varchar](200) NULL,
	[WITHDRAWAL_DEDUCTION_UNITS] [varchar](50) NULL,
	[SCHEME_NAME_1] [varchar](120) NULL,
	[SCHEME_AMOUNT_1] [varchar](50) NULL,
	[SCHEME_NAV_1] [varchar](50) NULL,
	[SCHEME_UNITS_1] [varchar](50) NULL,
	[FILLER_1] [varchar](50) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[FILLER_5] [varchar](50) NULL,
	[FILLER_6] [varchar](50) NULL,
	[FILLER_7] [varchar](50) NULL,
	[FILLER_8] [varchar](50) NULL,
	[FILLER_9] [varchar](50) NULL,
	[FILLER_10] [varchar](50) NULL,
	[FILLER_11] [varchar](50) NULL,
	[FILLER_12] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_LEGACY_UNIT_OPEN_BAL]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_LEGACY_UNIT_OPEN_BAL](
	[PRAN] [varchar](12) NULL,
	[TRANSACTION_BLOCK_COUNT] [varchar](20) NULL,
	[NUMBER_OF_SCHEMES] [varchar](20) NULL,
	[FROM_DATE] [varchar](20) NULL,
	[NARRATION] [varchar](100) NULL,
	[SCHEME_NAME] [varchar](75) NULL,
	[SCHEME_UNITS] [varchar](50) NULL,
	[FILLER_1] [varchar](50) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[FILLER_5] [varchar](50) NULL,
	[FILLER_6] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_NOM_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_NOM_DTLS](
	[PRAN] [varchar](12) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[NOMINEE_NAME_1] [varchar](175) NULL,
	[PERCENTAGE_1] [varchar](20) NULL,
	[NOMINEE_NAME_2] [varchar](175) NULL,
	[PERCENTAGE_2] [varchar](20) NULL,
	[NOMINEE_NAME_3] [varchar](175) NULL,
	[PERCENTAGE_3] [varchar](20) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_PRAN_MASTER]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_PRAN_MASTER](
	[PRAN] [varchar](50) NULL,
	[TIER1_STATUS] [varchar](max) NULL,
	[TIER2_STATUS] [varchar](max) NULL,
	[TIER2_TAX_SAVER_STATUS] [varchar](max) NULL,
	[GENERATION_DATE] [varchar](100) NULL,
	[INVESTMENT_CHOICE] [varchar](200) NULL,
	[SUBSCRIBER_FIRST_NAME] [varchar](200) NULL,
	[SUBSCRIBER_MIDDLE_NAME] [varchar](200) NULL,
	[SUBSCRIBER_LAST_NAME] [varchar](200) NULL,
	[SUBSCRIBER_CORR_ADDR_LN1] [varchar](500) NULL,
	[SUBSCRIBER_CORR_ADDR_LN2] [varchar](500) NULL,
	[SUBSCRIBER_CORR_ADDR_LN3] [varchar](500) NULL,
	[ROAD_STREET_NO] [varchar](200) NULL,
	[LANDMARK] [varchar](200) NULL,
	[SUBSCRIBER_CORR_ADDR_LN4] [varchar](500) NULL,
	[SUBSCRIBER_CORR_PIN_CODE] [varchar](50) NULL,
	[SUBSCRIBER_CORR_STATE_CODE] [varchar](100) NULL,
	[SUBSCRIBER_CORR_COUNTRY_CODE] [varchar](200) NULL,
	[DDO_REG_NO] [varchar](100) NULL,
	[DDO_OFFICE_NAME] [varchar](500) NULL,
	[PAO_REG_NO] [varchar](100) NULL,
	[PAO_NAME] [varchar](500) NULL,
	[IFA_STATUS] [varchar](50) NULL,
	[PAO_GOV_TYPE] [varchar](50) NULL,
	[PAO_TYPE] [varchar](50) NULL,
	[LANGUAGE_FLAG] [varchar](50) NULL,
	[SUBSCRIBER_HINDI_FIRST_NAME] [varchar](500) NULL,
	[SUBSCRIBER_HINDI_MIDDLE_NAME] [varchar](500) NULL,
	[SUBSCRIBER_HINDI_LAST_NAME] [varchar](500) NULL,
	[MOBILE_NUMBER] [varchar](50) NULL,
	[EMAIL_ID] [varchar](500) NULL,
	[DOB] [varchar](50) NULL,
	[TIER1_VIRTUAL_ACCOUNT_STATUS] [varchar](max) NULL,
	[TIER2_VIRTUAL_ACCOUNT_STATUS] [varchar](max) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_SCHEME_PREF_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_SCHEME_PREF_DTLS](
	[PRAN] [varchar](12) NULL,
	[SCHEME_NAME] [varchar](120) NULL,
	[SCHEME_PERCENTAGE] [varchar](50) NULL,
	[SCHEME_NO] [varchar](75) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_TOTAL_INV_DTLS_BLOCK2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_TOTAL_INV_DTLS_BLOCK2](
	[PRAN] [varchar](12) NULL,
	[COST_OF_INVESTMENT] [varchar](50) NULL,
	[VALUE_AT_NAV] [varchar](50) NULL,
	[UNREALIZED_GAIN_LOSS] [varchar](50) NULL,
	[RETURN_ON_INVESTMENT_XIRR] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[NO_OF_CONTRIBUTION_LAST_FY] [varchar](20) NULL,
	[FINANCIAL_YEAR_XIRR] [varchar](50) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_TOTAL_INV_REDEM_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_TOTAL_INV_REDEM_DTLS](
	[PRAN] [varchar](12) NULL,
	[NARRATION] [varchar](150) NULL,
	[AMOUNT] [varchar](50) NULL,
	[TRANS_DATE] [varchar](20) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_TOTAL_TXN_DTLS_PART2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_TOTAL_TXN_DTLS_PART2](
	[PRAN] [varchar](max) NULL,
	[TRANSACTION_DETAILS_BLOCK_COUNT] [varchar](max) NULL,
	[NUMBER_OF_SCHEMES] [varchar](max) NULL,
	[CLOSING_BALANCE] [varchar](max) NULL,
	[SCHEME_NAME_1] [varchar](max) NULL,
	[SCHEME_UNITS_1] [varchar](max) NULL,
	[SCHEME_AMOUNT_1] [varchar](max) NULL,
	[SCHEME_NAME_2] [varchar](max) NULL,
	[SCHEME_UNITS_2] [varchar](max) NULL,
	[SCHEME_AMOUNT_2] [varchar](max) NULL,
	[SCHEME_NAME_3] [varchar](max) NULL,
	[SCHEME_UNITS_3] [varchar](max) NULL,
	[SCHEME_AMOUNT_3] [varchar](max) NULL,
	[FILLER_1] [varchar](max) NULL,
	[FILLER_2] [varchar](max) NULL,
	[FILLER_3] [varchar](max) NULL,
	[STATEMENT_DATE] [varchar](max) NULL,
	[TIER_TYPE] [varchar](max) NULL
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_TXN_DTLS_PART]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_TXN_DTLS_PART](
	[PRAN] [varchar](12) NULL,
	[TRANSACTION_BLOCK_COUNT] [varchar](20) NULL,
	[NUMBER_OF_SCHEMES] [varchar](20) NULL,
	[TRANS_DATE] [varchar](20) NULL,
	[PARTICULARS] [varchar](200) NULL,
	[WITHDRAWAL_DEDUCTION_UNITS] [varchar](50) NULL,
	[SCHEME_NAME_1] [varchar](120) NULL,
	[SCHEME_AMOUNT_1] [varchar](50) NULL,
	[SCHEME_NAV_1] [varchar](50) NULL,
	[SCHEME_UNITS_1] [varchar](50) NULL,
	[SCHEME_NAME_2] [varchar](120) NULL,
	[SCHEME_AMOUNT_2] [varchar](50) NULL,
	[SCHEME_NAV_2] [varchar](50) NULL,
	[SCHEME_UNITS_2] [varchar](50) NULL,
	[SCHEME_NAME_3] [varchar](120) NULL,
	[SCHEME_AMOUNT_3] [varchar](50) NULL,
	[SCHEME_NAV_3] [varchar](50) NULL,
	[SCHEME_UNITS_3] [varchar](50) NULL,
	[FILLER_1] [varchar](max) NULL,
	[FILLER_2] [varchar](50) NULL,
	[FILLER_3] [varchar](50) NULL,
	[FILLER_4] [varchar](50) NULL,
	[TIER_TYPE] [varchar](2) NULL
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_UNIT_OPEN_BAL]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_UNIT_OPEN_BAL](
	[PRAN] [varchar](max) NULL,
	[TRANSACTION_BLOCK_COUNT] [varchar](max) NULL,
	[NUMBER_OF_SCHEMES] [varchar](max) NULL,
	[FROM_DATE] [varchar](max) NULL,
	[NARRATION] [varchar](max) NULL,
	[SCHEME_NAME_1] [varchar](max) NULL,
	[SCHEME_UNITS_1] [varchar](max) NULL,
	[SCHEME_NAME_2] [varchar](max) NULL,
	[SCHEME_UNITS_2] [varchar](max) NULL,
	[SCHEME_NAME_3] [varchar](max) NULL,
	[SCHEME_UNITS_3] [varchar](max) NULL,
	[FILLER_1] [varchar](max) NULL,
	[FILLER_2] [varchar](max) NULL,
	[TIER_TYPE] [varchar](max) NULL
) ON [PRIMARY] TEXTIMAGE_ON [PRIMARY]
GO
/****** Object:  Table [dbo].[STG_UPS_IC_BC]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[STG_UPS_IC_BC](
	[PRAN] [varchar](50) NULL,
	[OPEN_BALANCE] [varchar](200) NULL,
	[CURRENT_BALANCE] [varchar](200) NULL,
	[DIFFERENCE] [varchar](200) NULL
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[TOTAL_INV_REDEM_DTLS]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[TOTAL_INV_REDEM_DTLS](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[NARRATION] [varchar](150) NULL,
	[AMOUNT] [decimal](22, 2) NULL,
	[TRANS_DATE] [date] NULL,
	[TIER_TYPE] [varchar](2) NULL,
	[ImportId] [bigint] NOT NULL,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
/****** Object:  Table [dbo].[UPS_IC_BC]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE TABLE [dbo].[UPS_IC_BC](
	[Id] [bigint] IDENTITY(1,1) NOT NULL,
	[PRAN] [numeric](12, 0) NOT NULL,
	[OPEN_BALANCE] [decimal](22, 2) NULL,
	[CURRENT_BALANCE] [decimal](22, 2) NULL,
	[DIFFERENCE] [decimal](22, 2) NULL,
	[ImportId] [bigint] NOT NULL,
PRIMARY KEY CLUSTERED 
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_CHANGE_SUBSCRIBER_DTLS_PranClass_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_CHANGE_SUBSCRIBER_DTLS_PranClass_v2] ON [dbo].[CHANGE_SUBSCRIBER_DTLS]
(
	[ImportId] ASC,
	[PRAN_BI] ASC,
	[NORM_CHANGE_TYPE] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_v2] ON [dbo].[CHANGE_SUBSCRIBER_DTLS]
(
	[ImportId] ASC,
	[NORM_TIER_FLAG] ASC,
	[PRAN_BI] ASC,
	[CHANGE_DATE] ASC
)
INCLUDE([NORM_CHANGE_TYPE],[CHANGE_TYPE_DES]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_Window]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_CHANGE_SUBSCRIBER_DTLS_StateT1Non_Window] ON [dbo].[CHANGE_SUBSCRIBER_DTLS]
(
	[ImportId] ASC,
	[TIER_TYPE_FLAG] ASC,
	[PRAN] ASC,
	[CHANGE_DATE] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_ExcludedPRAN_Id]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_ExcludedPRAN_Id] ON [dbo].[ExcludedPRAN]
(
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [UX_ExcludedPRAN_Id]    Script Date: 20-05-2026 13:05:13 ******/
CREATE UNIQUE NONCLUSTERED INDEX [UX_ExcludedPRAN_Id] ON [dbo].[ExcludedPRAN]
(
	[Id] ASC
)
WHERE ([Id] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [UX_ExcludedPRAN_PRAN]    Script Date: 20-05-2026 13:05:13 ******/
CREATE UNIQUE NONCLUSTERED INDEX [UX_ExcludedPRAN_PRAN] ON [dbo].[ExcludedPRAN]
(
	[PRAN] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [UX_ImportHistory_Remarks]    Script Date: 20-05-2026 13:05:13 ******/
CREATE UNIQUE NONCLUSTERED INDEX [UX_ImportHistory_Remarks] ON [dbo].[ImportHistory]
(
	[Remarks] ASC
)
WHERE ([Remarks] IS NOT NULL)
WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, IGNORE_DUP_KEY = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_INV_REDEM_DTLS_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_INV_REDEM_DTLS_StateT1Non_v2] ON [dbo].[INV_REDEM_DTLS]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC,
	[TRANS_DATE] ASC
)
INCLUDE([PARTICULARS],[EMPLOYEE_CONTRIBUTION],[EMPLOYER_CONTRIBUTION],[TOTAL_AMOUNT],[UPLOADED_PROCESSED_BY]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_INV_REDEM_DTLS_StateT1Non_Window]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_INV_REDEM_DTLS_StateT1Non_Window] ON [dbo].[INV_REDEM_DTLS]
(
	[ImportId] ASC,
	[TIER_TYPE] ASC,
	[PRAN] ASC,
	[TRANS_DATE] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non] ON [dbo].[INVESTMENT_DETAILS_BLOCK1]
(
	[ImportId] ASC,
	[TIER_TYPE] ASC,
	[PRAN] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_INVESTMENT_DETAILS_BLOCK1_StateT1Non_v2] ON [dbo].[INVESTMENT_DETAILS_BLOCK1]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC
)
INCLUDE([STATEMENT_TO_DATE],[TOTAL_CONTRIBUTION],[CURRENT_VALUATION],[GAIN_LOSS]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_INVESTMENT_DETAILS_BLOCK2_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_INVESTMENT_DETAILS_BLOCK2_StateT1Non_v2] ON [dbo].[INVESTMENT_DETAILS_BLOCK2]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC
)
INCLUDE([STATEMENT_TO_DATE],[PFM_SCHEME],[TOTAL_CONTRIBUTION],[TOTAL_UNITS],[LATEST_NAV],[NAV_DATE],[VALUE_AT_NAV],[UNREALIZED_GAIN_LOSS]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_LEGACY_INVST_DTLS_BLK2_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_LEGACY_INVST_DTLS_BLK2_StateT1Non_v2] ON [dbo].[LEGACY_INVST_DTLS_BLK2]
(
	[ImportId] ASC,
	[PRAN_BI] ASC
)
INCLUDE([STATEMENT_TO_DATE],[PFM_SCHEME],[TOTAL_CONTRIBUTION],[TOTAL_UNITS],[LATEST_NAV],[NAV_DATE],[VALUE_AT_NAV],[UNREALIZED_GAIN_LOSS]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_LEGACY_TOT_TXN_DTLS_PART2_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_LEGACY_TOT_TXN_DTLS_PART2_StateT1Non_v2] ON [dbo].[LEGACY_TOT_TXN_DTLS_PART2]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC,
	[STATEMENT_DATE] ASC
)
INCLUDE([CLOSING_BALANCE],[SCHEME_NAME_1],[SCHEME_UNITS_1],[SCHEME_AMOUNT_1]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_LEGACY_TXN_DTLS_PART_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_LEGACY_TXN_DTLS_PART_StateT1Non_v2] ON [dbo].[LEGACY_TXN_DTLS_PART]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC,
	[TRANS_DATE] ASC
)
INCLUDE([PARTICULARS],[WITHDRAWAL_DEDUCTION_UNITS],[SCHEME_NAME_1],[SCHEME_AMOUNT_1],[SCHEME_NAV_1],[SCHEME_UNITS_1]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_LEGACY_UNIT_OPEN_BAL_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_LEGACY_UNIT_OPEN_BAL_StateT1Non_v2] ON [dbo].[LEGACY_UNIT_OPEN_BAL]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC,
	[FROM_DATE] ASC
)
INCLUDE([NARRATION],[SCHEME_NAME],[SCHEME_UNITS]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_NOM_DTLS_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_NOM_DTLS_StateT1Non_v2] ON [dbo].[NOM_DTLS]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC
)
INCLUDE([NOMINEE_NAME_1],[PERCENTAGE_1],[NOMINEE_NAME_2],[PERCENTAGE_2],[NOMINEE_NAME_3],[PERCENTAGE_3]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
/****** Object:  Index [IX_PRAN_MASTER_ImportId_Id]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_PRAN_MASTER_ImportId_Id] ON [dbo].[PRAN_MASTER]
(
	[ImportId] ASC,
	[Id] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_PRAN_MASTER_ImportId_PRAN]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_PRAN_MASTER_ImportId_PRAN] ON [dbo].[PRAN_MASTER]
(
	[ImportId] ASC,
	[PRAN] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_PRAN_MASTER_StateT1Non_ImportPran]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_PRAN_MASTER_StateT1Non_ImportPran] ON [dbo].[PRAN_MASTER]
(
	[ImportId] ASC,
	[PRAN] ASC
)
INCLUDE([TIER1_STATUS]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_PRAN_MASTER_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_PRAN_MASTER_StateT1Non_v2] ON [dbo].[PRAN_MASTER]
(
	[ImportId] ASC,
	[PRAN_BI] ASC
)
INCLUDE([SUBSCRIBER_CORR_PIN_CODE],[SUBSCRIBER_FIRST_NAME],[SUBSCRIBER_MIDDLE_NAME],[SUBSCRIBER_LAST_NAME],[SUBSCRIBER_CORR_ADDR_LN1],[SUBSCRIBER_CORR_ADDR_LN2],[SUBSCRIBER_CORR_ADDR_LN3],[SUBSCRIBER_CORR_ADDR_LN4],[SUBSCRIBER_CORR_STATE_CODE],[SUBSCRIBER_CORR_COUNTRY_CODE],[ROAD_STREET_NO],[LANDMARK],[DDO_REG_NO],[DDO_OFFICE_NAME],[PAO_REG_NO],[PAO_NAME],[IFA_STATUS],[PAO_GOV_TYPE],[PAO_TYPE],[LANGUAGE_FLAG],[SUBSCRIBER_HINDI_FIRST_NAME],[SUBSCRIBER_HINDI_MIDDLE_NAME],[SUBSCRIBER_HINDI_LAST_NAME],[MOBILE_NUMBER],[EMAIL_ID],[DOB],[GENERATION_DATE],[INVESTMENT_CHOICE]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_SCHEME_PREF_DTLS_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_SCHEME_PREF_DTLS_StateT1Non_v2] ON [dbo].[SCHEME_PREF_DTLS]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC
)
INCLUDE([SCHEME_NAME],[SCHEME_PERCENTAGE],[SCHEME_NO]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_State_GlobalSortIndex_Lookup]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_State_GlobalSortIndex_Lookup] ON [dbo].[State_GlobalSortIndex]
(
	[ImportId] ASC,
	[TierNo] ASC,
	[Category] ASC
)
INCLUDE([PRAN],[RowNo],[RW],[SID],[RefreshedAtUtc]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_State_GlobalSortIndex_T1Non_PranLookup]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_State_GlobalSortIndex_T1Non_PranLookup] ON [dbo].[State_GlobalSortIndex]
(
	[ImportId] ASC,
	[TierNo] ASC,
	[Category] ASC,
	[PRAN] ASC
)
INCLUDE([RowNo],[RW],[SID]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_State_GlobalSortIndex_T1Non_RowWindow]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_State_GlobalSortIndex_T1Non_RowWindow] ON [dbo].[State_GlobalSortIndex]
(
	[ImportId] ASC,
	[TierNo] ASC,
	[Category] ASC,
	[RowNo] ASC
)
INCLUDE([PRAN],[RW],[SID]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
/****** Object:  Index [IX_State_T1NonSub_SchemeSnapshot_RowNo]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_State_T1NonSub_SchemeSnapshot_RowNo] ON [dbo].[State_T1NonSub_SchemeSnapshot]
(
	[ImportId] ASC,
	[ROW_NO] ASC,
	[PRAN_BI] ASC
)
INCLUDE([DATA_TIER],[STATEMENT_TO_DATE],[SCHEME_NAME],[TOTAL_CONTRIBUTION],[TOTAL_UNITS],[LATEST_NAV],[NAV_DATE],[VALUE_AT_NAV],[UNREALIZED_GAIN_LOSS],[ALLOCATION],[SCHEME_NO],[SCHEME_COUNT],[SCHEME_SOURCE],[rn]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ANSI_PADDING ON
GO
/****** Object:  Index [IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non] ON [dbo].[TOTAL_INV_DTLS_BLOCK2]
(
	[ImportId] ASC,
	[TIER_TYPE] ASC,
	[PRAN] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_TOTAL_INV_DTLS_BLOCK2_StateT1Non_v2] ON [dbo].[TOTAL_INV_DTLS_BLOCK2]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC
)
INCLUDE([RETURN_ON_INVESTMENT_XIRR]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_TOTAL_TXN_DTLS_PART2_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_TOTAL_TXN_DTLS_PART2_StateT1Non_v2] ON [dbo].[TOTAL_TXN_DTLS_PART2]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC,
	[STATEMENT_DATE] ASC
)
INCLUDE([CLOSING_BALANCE],[SCHEME_NAME_1],[SCHEME_UNITS_1],[SCHEME_AMOUNT_1],[SCHEME_NAME_2],[SCHEME_UNITS_2],[SCHEME_AMOUNT_2],[SCHEME_NAME_3],[SCHEME_UNITS_3],[SCHEME_AMOUNT_3]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_TXN_DTLS_PART_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_TXN_DTLS_PART_StateT1Non_v2] ON [dbo].[TXN_DTLS_PART]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC,
	[TRANS_DATE] ASC
)
INCLUDE([PARTICULARS],[WITHDRAWAL_DEDUCTION_UNITS],[SCHEME_NAME_1],[SCHEME_AMOUNT_1],[SCHEME_NAV_1],[SCHEME_UNITS_1],[SCHEME_NAME_2],[SCHEME_AMOUNT_2],[SCHEME_NAV_2],[SCHEME_UNITS_2],[SCHEME_NAME_3],[SCHEME_AMOUNT_3],[SCHEME_NAV_3],[SCHEME_UNITS_3]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
SET ARITHABORT ON
SET CONCAT_NULL_YIELDS_NULL ON
SET QUOTED_IDENTIFIER ON
SET ANSI_NULLS ON
SET ANSI_PADDING ON
SET ANSI_WARNINGS ON
SET NUMERIC_ROUNDABORT OFF
GO
/****** Object:  Index [IX_UNIT_OPEN_BAL_StateT1Non_v2]    Script Date: 20-05-2026 13:05:13 ******/
CREATE NONCLUSTERED INDEX [IX_UNIT_OPEN_BAL_StateT1Non_v2] ON [dbo].[UNIT_OPEN_BAL]
(
	[ImportId] ASC,
	[NORM_TIER_TYPE] ASC,
	[PRAN_BI] ASC,
	[FROM_DATE] ASC
)
INCLUDE([NARRATION],[SCHEME_NAME_1],[SCHEME_UNITS_1],[SCHEME_NAME_2],[SCHEME_UNITS_2],[SCHEME_NAME_3],[SCHEME_UNITS_3]) WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, SORT_IN_TEMPDB = OFF, DROP_EXISTING = OFF, ONLINE = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON, FILLFACTOR = 100, OPTIMIZE_FOR_SEQUENTIAL_KEY = OFF, DATA_COMPRESSION = PAGE) ON [PRIMARY]
GO
ALTER TABLE [dbo].[FileHistory] ADD  DEFAULT (getdate()) FOR [CreatedOn]
GO
ALTER TABLE [dbo].[ImportHistory] ADD  DEFAULT (getdate()) FOR [ImportStarted]
GO
ALTER TABLE [dbo].[State_GlobalSortIndex] ADD  CONSTRAINT [DF_State_GlobalSortIndex_CreatedAtUtc]  DEFAULT (sysutcdatetime()) FOR [CreatedAtUtc]
GO
ALTER TABLE [dbo].[State_GlobalSortIndex] ADD  CONSTRAINT [DF_State_GlobalSortIndex_RefreshedAtUtc]  DEFAULT (sysutcdatetime()) FOR [RefreshedAtUtc]
GO
ALTER TABLE [dbo].[State_GlobalSortIndex]  WITH NOCHECK ADD  CONSTRAINT [CK_State_GlobalSortIndex_Category] CHECK  (([Category]='SCHEME' OR [Category]='NON_SUBSCRIBER' OR [Category]='SUBSCRIBER'))
GO
ALTER TABLE [dbo].[State_GlobalSortIndex] CHECK CONSTRAINT [CK_State_GlobalSortIndex_Category]
GO
ALTER TABLE [dbo].[State_GlobalSortIndex]  WITH NOCHECK ADD  CONSTRAINT [CK_State_GlobalSortIndex_Tier] CHECK  (([TierNo]>=(1) AND [TierNo]<=(5)))
GO
ALTER TABLE [dbo].[State_GlobalSortIndex] CHECK CONSTRAINT [CK_State_GlobalSortIndex_Tier]
GO
/****** Object:  StoredProcedure [dbo].[SP_ACCT_MANAGEMENT]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_ACCT_MANAGEMENT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(c.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
            TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
            c.[CHANGE_TYPE_DES]
        FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
        INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
        c.[CHANGE_TYPE_DES]
    FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
    INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_ACCT_MANAGEMENT_NON]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   1. SP_ACCT_MANAGEMENT_NON
   ============================================================ */
CREATE   PROCEDURE [dbo].[SP_ACCT_MANAGEMENT_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            c.PRAN_BI AS PRAN,
            c.PRAN_BI AS Id,
            c.NORM_TIER_FLAG AS DATA_TIER,
            c.CHANGE_DATE AS [Change Date],
            c.CHANGE_TYPE_DES
        FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN_BI  = c.PRAN_BI
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN     = c.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND c.ImportId = @ImportId
          AND c.NORM_TIER_FLAG = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY c.PRAN_BI, c.CHANGE_DATE;
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
        c.[CHANGE_TYPE_DES]
    FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_ACCT_MANAGEMENT_SCHEME]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_ACCT_MANAGEMENT_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(c.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
            TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
            c.[CHANGE_TYPE_DES]
        FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
        c.[CHANGE_TYPE_DES]
    FROM dbo.CHANGE_SUBSCRIBER_DTLS AS c
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_ACCT_MANAGEMENTT2]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_ACCT_MANAGEMENTT2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,       -- ✅ ADDED
    @EndRow int = NULL          -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING FIRST SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20)),
                UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG])))
            ) AS SId_STR,

            TRY_CAST(c.[PRAN] AS bigint) AS Id,

            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1
                ELSE 2
            END AS T,

            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS T_STR,

            TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS ChangeDate,

            c.[CHANGE_TYPE_DES] AS ChangeHeading

        FROM dbo.CHANGE_SUBSCRIBER_DTLS c

        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX JOIN
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.Category = N'SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            TRY_CAST(c.[PRAN] AS bigint),
            TRY_CONVERT(date, c.[CHANGE_DATE], 105),
            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1 
                ELSE 2 
            END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20)),
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG])))
        ) AS SId_STR,

        TRY_CAST(c.[PRAN] AS bigint) AS Id,

        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1
            ELSE 2
        END AS T,

        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS T_STR,

        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS ChangeDate,

        c.[CHANGE_TYPE_DES] AS ChangeHeading

    FROM dbo.CHANGE_SUBSCRIBER_DTLS c

    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)

    ORDER BY 
        TRY_CAST(c.[PRAN] AS bigint),
        TRY_CONVERT(date, c.[CHANGE_DATE], 105),
        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1 
            ELSE 2 
        END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_ACCT_MANAGEMENTT2_NON]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_ACCT_MANAGEMENTT2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,       -- ✅ ADDED
    @EndRow int = NULL          -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING FIRST SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20)),
                UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG])))
            ) AS SId_STR,

            TRY_CAST(c.[PRAN] AS bigint) AS Id,

            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1
                ELSE 2
            END AS T,

            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS T_STR,

            TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS ChangeDate,

            c.[CHANGE_TYPE_DES] AS ChangeHeading

        FROM dbo.CHANGE_SUBSCRIBER_DTLS c

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX JOIN
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            TRY_CAST(c.[PRAN] AS bigint),
            TRY_CONVERT(date, c.[CHANGE_DATE], 105),
            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1 
                ELSE 2 
            END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20)),
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG])))
        ) AS SId_STR,

        TRY_CAST(c.[PRAN] AS bigint) AS Id,

        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1
            ELSE 2
        END AS T,

        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS T_STR,

        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS ChangeDate,

        c.[CHANGE_TYPE_DES] AS ChangeHeading

    FROM dbo.CHANGE_SUBSCRIBER_DTLS c

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)

    ORDER BY 
        TRY_CAST(c.[PRAN] AS bigint),
        TRY_CONVERT(date, c.[CHANGE_DATE], 105),
        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1 
            ELSE 2 
        END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_ACCT_MANAGEMENTT2_SCHEME]    Script Date: 20-05-2026 13:05:13 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_ACCT_MANAGEMENTT2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,       -- ✅ ADDED
    @EndRow int = NULL          -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING FIRST SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20)),
                UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG])))
            ) AS SId_STR,

            TRY_CAST(c.[PRAN] AS bigint) AS Id,

            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1
                ELSE 2
            END AS T,

            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS T_STR,

            TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS ChangeDate,

            c.[CHANGE_TYPE_DES] AS ChangeHeading

        FROM dbo.CHANGE_SUBSCRIBER_DTLS c

        INNER JOIN dbo.vw_State_T2SchemeUniverse u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX JOIN
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.Category = N'SCHEME'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            TRY_CAST(c.[PRAN] AS bigint),
            TRY_CONVERT(date, c.[CHANGE_DATE], 105),
            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1 
                ELSE 2 
            END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20)),
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG])))
        ) AS SId_STR,

        TRY_CAST(c.[PRAN] AS bigint) AS Id,

        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1
            ELSE 2
        END AS T,

        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS T_STR,

        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS ChangeDate,

        c.[CHANGE_TYPE_DES] AS ChangeHeading

    FROM dbo.CHANGE_SUBSCRIBER_DTLS c

    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)

    ORDER BY 
        TRY_CAST(c.[PRAN] AS bigint),
        TRY_CONVERT(date, c.[CHANGE_DATE], 105),
        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) = 'T1' THEN 1 
            ELSE 2 
        END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_CONTRIBUTION_QUERY]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_CONTRIBUTION_QUERY]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(c.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, c.[TRANS_DATE], 105) AS [Date],
            c.[Particulars],
            TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
            TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
            TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS [Total (in Rs.)],
            c.[UPLOADED_PROCESSED_BY]
        FROM dbo.INV_REDEM_DTLS AS c
        INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS [Date],
        c.[Particulars],
        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS [Total (in Rs.)],
        c.[UPLOADED_PROCESSED_BY]
    FROM dbo.INV_REDEM_DTLS AS c
    INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_CONTRIBUTION_QUERY_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   2. SP_CONTRIBUTION_QUERY_NON
   ============================================================ */
CREATE   PROCEDURE [dbo].[SP_CONTRIBUTION_QUERY_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            c.PRAN_BI AS PRAN,
            c.PRAN_BI AS Id,
            c.NORM_TIER_TYPE AS DATA_TIER,
            c.TRANS_DATE AS [Date],
            c.PARTICULARS,
            CAST(c.EMPLOYEE_CONTRIBUTION AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
            CAST(c.EMPLOYER_CONTRIBUTION AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
            CAST(c.TOTAL_AMOUNT          AS decimal(22, 2)) AS [Total (in Rs.)],
            c.UPLOADED_PROCESSED_BY
        FROM dbo.INV_REDEM_DTLS AS c
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN_BI  = c.PRAN_BI
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN     = c.PRAN_BI
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND c.ImportId = @ImportId
          AND c.NORM_TIER_TYPE = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY c.PRAN_BI, c.TRANS_DATE;
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS [Date],
        c.[Particulars],
        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS [Total (in Rs.)],
        c.[UPLOADED_PROCESSED_BY]
    FROM dbo.INV_REDEM_DTLS AS c
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_CONTRIBUTION_QUERY_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_CONTRIBUTION_QUERY_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(c.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, c.[TRANS_DATE], 105) AS [Date],
            c.[Particulars],
            TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
            TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
            TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS [Total (in Rs.)],
            c.[UPLOADED_PROCESSED_BY]
        FROM dbo.INV_REDEM_DTLS AS c
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
        RETURN;
    END;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        TRY_CAST(c.[PRAN] AS bigint) AS Id,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS [Date],
        c.[Particulars],
        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS [Total (in Rs.)],
        c.[UPLOADED_PROCESSED_BY]
    FROM dbo.INV_REDEM_DTLS AS c
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
    WHERE u.ImportId = @ImportId
      AND UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = N'T1'
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_CONTRIBUTION_QUERYT2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_CONTRIBUTION_QUERYT2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,     -- ✅ ADDED
    @EndRow int = NULL        -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING T1 SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20)),
                UPPER(LTRIM(RTRIM(c.[TIER_TYPE])))
            ) AS SId_STR,

            TRY_CAST(c.[PRAN] AS bigint) AS Id,

            TRY_CONVERT(date, c.[TRANS_DATE], 105) AS REDEMDate,

            c.[Particulars] AS REDEMHeading,

            TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS Employee,
            TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS Employer,
            TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS Total,

            c.[UPLOADED_PROCESSED_BY] AS Bank,

            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1
                ELSE 2
            END AS T,

            UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS T_STR

        FROM dbo.INV_REDEM_DTLS c

        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX JOIN
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.Category = N'SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            Id,
            REDEMDate,
            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1 
                ELSE 2 
            END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20)),
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE])))
        ) AS SId_STR,

        TRY_CAST(c.[PRAN] AS bigint) AS Id,

        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS REDEMDate,

        c.[Particulars] AS REDEMHeading,

        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS Employee,
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS Employer,
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS Total,

        c.[UPLOADED_PROCESSED_BY] AS Bank,

        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1
            ELSE 2
        END AS T,

        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS T_STR

    FROM dbo.INV_REDEM_DTLS c

    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)

    ORDER BY 
        Id,
        REDEMDate,
        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1 
            ELSE 2 
        END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_CONTRIBUTION_QUERYT2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_CONTRIBUTION_QUERYT2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,     -- ✅ ADDED
    @EndRow int = NULL        -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING T1 SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20)),
                UPPER(LTRIM(RTRIM(c.[TIER_TYPE])))
            ) AS SId_STR,

            TRY_CAST(c.[PRAN] AS bigint) AS Id,

            TRY_CONVERT(date, c.[TRANS_DATE], 105) AS REDEMDate,

            c.[Particulars] AS REDEMHeading,

            TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS Employee,
            TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS Employer,
            TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS Total,

            c.[UPLOADED_PROCESSED_BY] AS Bank,

            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1
                ELSE 2
            END AS T,

            UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS T_STR

        FROM dbo.INV_REDEM_DTLS c

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX JOIN
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            Id,
            REDEMDate,
            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1 
                ELSE 2 
            END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20)),
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE])))
        ) AS SId_STR,

        TRY_CAST(c.[PRAN] AS bigint) AS Id,

        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS REDEMDate,

        c.[Particulars] AS REDEMHeading,

        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS Employee,
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS Employer,
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS Total,

        c.[UPLOADED_PROCESSED_BY] AS Bank,

        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1
            ELSE 2
        END AS T,

        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS T_STR

    FROM dbo.INV_REDEM_DTLS c

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)

    ORDER BY 
        Id,
        REDEMDate,
        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1 
            ELSE 2 
        END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_CONTRIBUTION_QUERYT2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_CONTRIBUTION_QUERYT2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,     -- ✅ ADDED
    @EndRow int = NULL        -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING T1 SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(c.PRAN AS nvarchar(20)),
                UPPER(LTRIM(RTRIM(c.[TIER_TYPE])))
            ) AS SId_STR,

            TRY_CAST(c.[PRAN] AS bigint) AS Id,

            TRY_CONVERT(date, c.[TRANS_DATE], 105) AS REDEMDate,

            c.[Particulars] AS REDEMHeading,

            TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS Employee,
            TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS Employer,
            TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS Total,

            c.[UPLOADED_PROCESSED_BY] AS Bank,

            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1
                ELSE 2
            END AS T,

            UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS T_STR

        FROM dbo.INV_REDEM_DTLS c

        INNER JOIN dbo.vw_State_T2SchemeUniverse u
            ON u.ImportId = c.ImportId
           AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX JOIN
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = c.ImportId
           AND gsi.PRAN = TRY_CAST(c.[PRAN] AS bigint)
           AND gsi.Category = N'SCHEME'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            Id,
            REDEMDate,
            CASE 
                WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1 
                ELSE 2 
            END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(c.PRAN AS nvarchar(20)),
            UPPER(LTRIM(RTRIM(c.[TIER_TYPE])))
        ) AS SId_STR,

        TRY_CAST(c.[PRAN] AS bigint) AS Id,

        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS REDEMDate,

        c.[Particulars] AS REDEMHeading,

        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS Employee,
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS Employer,
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS Total,

        c.[UPLOADED_PROCESSED_BY] AS Bank,

        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1
            ELSE 2
        END AS T,

        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS T_STR

    FROM dbo.INV_REDEM_DTLS c

    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
      AND (@StartPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) >= @StartPran)
      AND (@EndPran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) <= @EndPran)

    ORDER BY 
        Id,
        REDEMDate,
        CASE 
            WHEN UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) = 'T1' THEN 1 
            ELSE 2 
        END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_FIRST_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_FIRST_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 1
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SubscriberUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 1
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_FIRST_SCHEME_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   7. SP_FIRST_SCHEME_NON  (ROW_NO = 1)
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[SP_FIRST_SCHEME_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 1
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        /* Fallback: snapshot empty -> normalized view path (Patch 4). */
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 1
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    /* Non-row-window branch preserved verbatim from Patch 4. */
    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 1
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_FIRST_SCHEME_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_FIRST_SCHEME_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 1
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 1
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_FIRST_SCHEMET2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_FIRST_SCHEMET2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,
            s.SCHEME_COUNT AS CTN,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 1
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,
        s.SCHEME_COUNT AS CTN,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 1
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_FIRST_SCHEMET2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_FIRST_SCHEMET2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,
            s.SCHEME_COUNT AS CTN,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 1
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,
        s.SCHEME_COUNT AS CTN,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 1
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_FIRST_SCHEMET2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_FIRST_SCHEMET2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHING T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,
            s.SCHEME_COUNT AS CTN,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2SchemeUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SCHEME'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 1
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,
        s.SCHEME_COUNT AS CTN,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 1
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_FORTH_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_FORTH_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 4
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SubscriberUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 4
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_FORTH_SCHEME_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   10. SP_FORTH_SCHEME_NON  (ROW_NO = 4)
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[SP_FORTH_SCHEME_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 4
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 4
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 4
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_FORTH_SCHEME_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_FORTH_SCHEME_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 4
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 4
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_FORTH_SCHEMET2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_FORTH_SCHEMET2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (ALIGNED WITH T1 SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 4
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 4
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_FORTH_SCHEMET2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_FORTH_SCHEMET2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (ALIGNED WITH T1 SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 4
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 4
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_FORTH_SCHEMET2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_FORTH_SCHEMET2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (ALIGNED WITH T1 SP)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SCHEME'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 4
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 4
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_NOMINEE_QUERY]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_NOMINEE_QUERY]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            n.NOMINEE_ROW,
            n.PRAN,
            n.PRAN AS Id,
            n.DATA_TIER,
            n.NOMINEE_NAME,
            n.NOMINEE_PERCENTAGE
        FROM dbo.vw_State_Nominee_Normalized AS n
        INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
            ON u.ImportId = n.ImportId
           AND u.PRAN = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN = n.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY n.PRAN, n.NOMINEE_ROW;
        RETURN;
    END;

    SELECT
        n.NOMINEE_ROW,
        n.PRAN,
        n.PRAN AS Id,
        n.DATA_TIER,
        n.NOMINEE_NAME,
        n.NOMINEE_PERCENTAGE
    FROM dbo.vw_State_Nominee_Normalized AS n
    INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN
    WHERE u.ImportId = @ImportId
      AND n.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)
    ORDER BY n.PRAN, n.NOMINEE_ROW;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_NOMINEE_QUERY_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   11. SP_NOMINEE_QUERY_NON
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[SP_NOMINEE_QUERY_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_NomineeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                n.NOMINEE_ROW,
                n.PRAN_BI AS PRAN,
                n.PRAN_BI AS Id,
                n.DATA_TIER,
                n.NOMINEE_NAME,
                n.NOMINEE_PERCENTAGE
            FROM dbo.State_T1NonSub_NomineeSnapshot AS n
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = n.ImportId
               AND gsi.PRAN     = n.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE n.ImportId = @ImportId
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY n.PRAN_BI, n.NOMINEE_ROW;
            RETURN;
        END;

        /* Fallback: view path (Patch 4). */
        SELECT
            n.NOMINEE_ROW,
            n.PRAN,
            n.PRAN AS Id,
            n.DATA_TIER,
            n.NOMINEE_NAME,
            n.NOMINEE_PERCENTAGE
        FROM dbo.vw_State_Nominee_Normalized AS n
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = n.ImportId
           AND u.PRAN_BI  = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN     = n.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY n.PRAN, n.NOMINEE_ROW;
        RETURN;
    END;

    /* Non-row-window branch preserved verbatim from Patch 4. */
    SELECT
        n.NOMINEE_ROW,
        n.PRAN,
        n.PRAN AS Id,
        n.DATA_TIER,
        n.NOMINEE_NAME,
        n.NOMINEE_PERCENTAGE
    FROM dbo.vw_State_Nominee_Normalized AS n
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN
    WHERE u.ImportId = @ImportId
      AND n.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)
    ORDER BY n.PRAN, n.NOMINEE_ROW;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_NOMINEE_QUERY_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_NOMINEE_QUERY_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            n.NOMINEE_ROW,
            n.PRAN,
            n.PRAN AS Id,
            n.DATA_TIER,
            n.NOMINEE_NAME,
            n.NOMINEE_PERCENTAGE
        FROM dbo.vw_State_Nominee_Normalized AS n
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = n.ImportId
           AND u.PRAN = n.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN = n.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND n.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY n.PRAN, n.NOMINEE_ROW;
        RETURN;
    END;

    SELECT
        n.NOMINEE_ROW,
        n.PRAN,
        n.PRAN AS Id,
        n.DATA_TIER,
        n.NOMINEE_NAME,
        n.NOMINEE_PERCENTAGE
    FROM dbo.vw_State_Nominee_Normalized AS n
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN
    WHERE u.ImportId = @ImportId
      AND n.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)
    ORDER BY n.PRAN, n.NOMINEE_ROW;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_NOMINEE_QUERYT2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_NOMINEE_QUERYT2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHED TO T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(n.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(n.PRAN AS nvarchar(20)),
                n.DATA_TIER
            ) AS SId_STR,

            n.NOMINEE_ROW AS R,

            n.PRAN AS Id,

            n.NOMINEE_NAME AS Nominee,

            n.NOMINEE_PERCENTAGE AS Share,

            CASE 
                WHEN n.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            n.DATA_TIER AS T_STR

        FROM dbo.vw_State_Nominee_Normalized n

        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = n.ImportId
           AND u.PRAN = n.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN = n.PRAN
           AND gsi.Category = N'SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            n.PRAN,
            CASE WHEN n.DATA_TIER = 'T1' THEN 1 ELSE 2 END,
            n.NOMINEE_ROW;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(n.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(n.PRAN AS nvarchar(20)),
            n.DATA_TIER
        ) AS SId_STR,

        n.NOMINEE_ROW AS R,

        n.PRAN AS Id,

        n.NOMINEE_NAME AS Nominee,

        n.NOMINEE_PERCENTAGE AS Share,

        CASE 
            WHEN n.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        n.DATA_TIER AS T_STR

    FROM dbo.vw_State_Nominee_Normalized n

    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)

    ORDER BY 
        n.PRAN,
        CASE WHEN n.DATA_TIER = 'T1' THEN 1 ELSE 2 END,
        n.NOMINEE_ROW;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_NOMINEE_QUERYT2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_NOMINEE_QUERYT2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHED TO T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(n.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(n.PRAN AS nvarchar(20)),
                n.DATA_TIER
            ) AS SId_STR,

            n.NOMINEE_ROW AS R,

            n.PRAN AS Id,

            n.NOMINEE_NAME AS Nominee,

            n.NOMINEE_PERCENTAGE AS Share,

            CASE 
                WHEN n.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            n.DATA_TIER AS T_STR

        FROM dbo.vw_State_Nominee_Normalized n

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = n.ImportId
           AND u.PRAN = n.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN = n.PRAN
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            n.PRAN,
            CASE WHEN n.DATA_TIER = 'T1' THEN 1 ELSE 2 END,
            n.NOMINEE_ROW;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(n.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(n.PRAN AS nvarchar(20)),
            n.DATA_TIER
        ) AS SId_STR,

        n.NOMINEE_ROW AS R,

        n.PRAN AS Id,

        n.NOMINEE_NAME AS Nominee,

        n.NOMINEE_PERCENTAGE AS Share,

        CASE 
            WHEN n.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        n.DATA_TIER AS T_STR

    FROM dbo.vw_State_Nominee_Normalized n

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)

    ORDER BY 
        n.PRAN,
        CASE WHEN n.DATA_TIER = 'T1' THEN 1 ELSE 2 END,
        n.NOMINEE_ROW;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_NOMINEE_QUERYT2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_NOMINEE_QUERYT2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHED TO T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(n.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(n.PRAN AS nvarchar(20)),
                n.DATA_TIER
            ) AS SId_STR,

            n.NOMINEE_ROW AS R,

            n.PRAN AS Id,

            n.NOMINEE_NAME AS Nominee,

            n.NOMINEE_PERCENTAGE AS Share,

            CASE 
                WHEN n.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            n.DATA_TIER AS T_STR

        FROM dbo.vw_State_Nominee_Normalized n

        INNER JOIN dbo.vw_State_T2SchemeUniverse u
            ON u.ImportId = n.ImportId
           AND u.PRAN = n.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = n.ImportId
           AND gsi.PRAN = n.PRAN
           AND gsi.Category = N'SCHEME'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            n.PRAN,
            CASE WHEN n.DATA_TIER = 'T1' THEN 1 ELSE 2 END,
            n.NOMINEE_ROW;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(n.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(n.PRAN AS nvarchar(20)),
            n.DATA_TIER
        ) AS SId_STR,

        n.NOMINEE_ROW AS R,

        n.PRAN AS Id,

        n.NOMINEE_NAME AS Nominee,

        n.NOMINEE_PERCENTAGE AS Share,

        CASE 
            WHEN n.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        n.DATA_TIER AS T_STR

    FROM dbo.vw_State_Nominee_Normalized n

    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR n.PRAN = @Pran)
      AND (@StartPran IS NULL OR n.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR n.PRAN <= @EndPran)

    ORDER BY 
        n.PRAN,
        CASE WHEN n.DATA_TIER = 'T1' THEN 1 ELSE 2 END,
        n.NOMINEE_ROW;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_SCHEME_LAYOUT]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_SCHEME_LAYOUT]
    @ImportId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    WITH Base AS
    (
        SELECT *
        FROM dbo.vw_State_SchemeSummary_Normalized
        WHERE ImportId = @ImportId
    ),

    Pivoted AS
    (
        SELECT
            PRAN,
            DATA_TIER,

            MAX(CASE WHEN ROW_NO = 1 THEN SCHEME_NAME END) AS Scheme1,
            MAX(CASE WHEN ROW_NO = 2 THEN SCHEME_NAME END) AS Scheme2,
            MAX(CASE WHEN ROW_NO = 3 THEN SCHEME_NAME END) AS Scheme3,

            MAX(CASE WHEN ROW_NO = 1 THEN TOTAL_CONTRIBUTION END) AS Contribution1,
            MAX(CASE WHEN ROW_NO = 2 THEN TOTAL_CONTRIBUTION END) AS Contribution2,
            MAX(CASE WHEN ROW_NO = 3 THEN TOTAL_CONTRIBUTION END) AS Contribution3,

            MAX(CASE WHEN ROW_NO = 1 THEN TOTAL_UNITS END) AS Units1,
            MAX(CASE WHEN ROW_NO = 2 THEN TOTAL_UNITS END) AS Units2,
            MAX(CASE WHEN ROW_NO = 3 THEN TOTAL_UNITS END) AS Units3,

            MAX(CASE WHEN ROW_NO = 1 THEN LATEST_NAV END) AS NAV1,
            MAX(CASE WHEN ROW_NO = 2 THEN LATEST_NAV END) AS NAV2,
            MAX(CASE WHEN ROW_NO = 3 THEN LATEST_NAV END) AS NAV3,

            MAX(SCHEME_COUNT) AS CT

        FROM Base
        GROUP BY PRAN, DATA_TIER
    )

    SELECT
        *,
        CT AS SECTION_TYPE
    FROM Pivoted
END
GO
/****** Object:  StoredProcedure [dbo].[SP_SECOND_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_SECOND_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 2
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SubscriberUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 2
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_SECOND_SCHEME_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   8. SP_SECOND_SCHEME_NON  (ROW_NO = 2)
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[SP_SECOND_SCHEME_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 2
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 2
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 2
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_SECOND_SCHEME_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_SECOND_SCHEME_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 2
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 2
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_SECOND_SCHEMET2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_SECOND_SCHEMET2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHED TO T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 2
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 2
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_SECOND_SCHEMET2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_SECOND_SCHEMET2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHED TO T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 2
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 2
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_SECOND_SCHEMET2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_SECOND_SCHEMET2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK (MATCHED TO T1 STRUCTURE)
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2SchemeUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SCHEME'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 2
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 2
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_STATEMENT_DATE]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_STATEMENT_DATE]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            t.PRAN,
            t.DATA_TIER,
            MIN(t.TXN_DATE) AS FYStart,
            MAX(t.TXN_DATE) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate
        FROM dbo.vw_State_Transaction_Normalized AS t
        INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN = t.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = t.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        GROUP BY t.PRAN, t.DATA_TIER
        ORDER BY t.PRAN;
        RETURN;
    END;

    SELECT
        t.PRAN,
        t.DATA_TIER,
        MIN(t.TXN_DATE) AS FYStart,
        MAX(t.TXN_DATE) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate
    FROM dbo.vw_State_Transaction_Normalized AS t
    INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN
    WHERE u.ImportId = @ImportId
      AND t.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
    GROUP BY t.PRAN, t.DATA_TIER
    ORDER BY t.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_STATEMENT_DATE_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_STATEMENT_DATE_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_StatementFySnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                f.PRAN_BI AS PRAN,
                f.DATA_TIER,
                f.MIN_TXN_DATE AS FYStart,
                f.MAX_TXN_DATE AS FYEnd,
                DATEADD(YEAR, 1, f.MIN_TXN_DATE) AS SDate,
                GETDATE() AS GDate
            FROM dbo.State_T1NonSub_StatementFySnapshot AS f
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = f.ImportId
               AND gsi.PRAN     = f.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE f.ImportId = @ImportId
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY f.PRAN_BI;
            RETURN;
        END;

        /* Fallback: view path (Patch 4). */
        SELECT
            t.PRAN,
            t.DATA_TIER,
            MIN(t.TXN_DATE) AS FYStart,
            MAX(t.TXN_DATE) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate
        FROM dbo.vw_State_Transaction_Normalized AS t
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN_BI  = t.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN     = t.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        GROUP BY t.PRAN, t.DATA_TIER
        ORDER BY t.PRAN;
        RETURN;
    END;

    SELECT
        t.PRAN,
        t.DATA_TIER,
        MIN(t.TXN_DATE) AS FYStart,
        MAX(t.TXN_DATE) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate
    FROM dbo.vw_State_Transaction_Normalized AS t
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN
    WHERE u.ImportId = @ImportId
      AND t.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
    GROUP BY t.PRAN, t.DATA_TIER
    ORDER BY t.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_STATEMENT_DATE_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_STATEMENT_DATE_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            t.PRAN,
            t.DATA_TIER,
            MIN(t.TXN_DATE) AS FYStart,
            MAX(t.TXN_DATE) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate
        FROM dbo.vw_State_Transaction_Normalized AS t
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN = t.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = t.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        GROUP BY t.PRAN, t.DATA_TIER
        ORDER BY t.PRAN;
        RETURN;
    END;

    SELECT
        t.PRAN,
        t.DATA_TIER,
        MIN(t.TXN_DATE) AS FYStart,
        MAX(t.TXN_DATE) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate
    FROM dbo.vw_State_Transaction_Normalized AS t
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN
    WHERE u.ImportId = @ImportId
      AND t.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
    GROUP BY t.PRAN, t.DATA_TIER
    ORDER BY t.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_STATEMENT_DATET2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_STATEMENT_DATET2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
                CAST(t.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
                CAST(t.PRAN AS nvarchar(20)),
                t.DATA_TIER
            ) AS SId_STR,

            t.PRAN AS Id,

            CASE 
                WHEN t.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            t.DATA_TIER AS T_STR,

            MIN(t.TXN_DATE) AS FYStart,
            MAX(t.TXN_DATE) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate

        FROM dbo.vw_State_Transaction_Normalized AS t

        INNER JOIN dbo.vw_State_T2SubscriberUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN = t.PRAN

        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = t.PRAN
           AND gsi.Category = N'SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        GROUP BY 
            t.PRAN,
            t.DATA_TIER

        ORDER BY 
            t.PRAN,
            CASE WHEN t.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    SELECT
        CONCAT(
            CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
            CAST(t.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
            CAST(t.PRAN AS nvarchar(20)),
            t.DATA_TIER
        ) AS SId_STR,

        t.PRAN AS Id,

        CASE 
            WHEN t.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        t.DATA_TIER AS T_STR,

        MIN(t.TXN_DATE) AS FYStart,
        MAX(t.TXN_DATE) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate

    FROM dbo.vw_State_Transaction_Normalized AS t

    INNER JOIN dbo.vw_State_T2SubscriberUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)

    GROUP BY 
        t.PRAN,
        t.DATA_TIER

    ORDER BY 
        t.PRAN,
        CASE WHEN t.DATA_TIER = 'T1' THEN 1 ELSE 2 END;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_STATEMENT_DATET2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_STATEMENT_DATET2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
                CAST(t.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
                CAST(t.PRAN AS nvarchar(20)),
                t.DATA_TIER
            ) AS SId_STR,

            t.PRAN AS Id,

            CASE 
                WHEN t.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            t.DATA_TIER AS T_STR,

            MIN(t.TXN_DATE) AS FYStart,
            MAX(t.TXN_DATE) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate

        FROM dbo.vw_State_Transaction_Normalized AS t

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN = t.PRAN

        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = t.PRAN
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        GROUP BY 
            t.PRAN,
            t.DATA_TIER

        ORDER BY 
            t.PRAN,
            CASE WHEN t.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    SELECT
        CONCAT(
            CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
            CAST(t.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
            CAST(t.PRAN AS nvarchar(20)),
            t.DATA_TIER
        ) AS SId_STR,

        t.PRAN AS Id,

        CASE 
            WHEN t.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        t.DATA_TIER AS T_STR,

        MIN(t.TXN_DATE) AS FYStart,
        MAX(t.TXN_DATE) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate

    FROM dbo.vw_State_Transaction_Normalized AS t

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)

    GROUP BY 
        t.PRAN,
        t.DATA_TIER

    ORDER BY 
        t.PRAN,
        CASE WHEN t.DATA_TIER = 'T1' THEN 1 ELSE 2 END;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_STATEMENT_DATET2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_STATEMENT_DATET2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            CONCAT(
                CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
                CAST(t.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
                CAST(t.PRAN AS nvarchar(20)),
                t.DATA_TIER
            ) AS SId_STR,

            t.PRAN AS Id,

            CASE 
                WHEN t.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            t.DATA_TIER AS T_STR,

            MIN(t.TXN_DATE) AS FYStart,
            MAX(t.TXN_DATE) AS FYEnd,
            DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
            GETDATE() AS GDate

        FROM dbo.vw_State_Transaction_Normalized AS t

        INNER JOIN dbo.vw_State_T2SchemeUniverse AS u
            ON u.ImportId = t.ImportId
           AND u.PRAN = t.PRAN

        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = t.ImportId
           AND gsi.PRAN = t.PRAN
           AND gsi.Category = N'SCHEME'

        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        GROUP BY 
            t.PRAN,
            t.DATA_TIER

        ORDER BY 
            t.PRAN,
            CASE WHEN t.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    SELECT
        CONCAT(
            CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
            CAST(t.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(MIN(u.[Subscriber Correspondence PIN Code]) AS nvarchar(10)),
            CAST(t.PRAN AS nvarchar(20)),
            t.DATA_TIER
        ) AS SId_STR,

        t.PRAN AS Id,

        CASE 
            WHEN t.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        t.DATA_TIER AS T_STR,

        MIN(t.TXN_DATE) AS FYStart,
        MAX(t.TXN_DATE) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate

    FROM dbo.vw_State_Transaction_Normalized AS t

    INNER JOIN dbo.vw_State_T2SchemeUniverse AS u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN

    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR t.PRAN = @Pran)
      AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR t.PRAN <= @EndPran)

    GROUP BY 
        t.PRAN,
        t.DATA_TIER

    ORDER BY 
        t.PRAN,
        CASE WHEN t.DATA_TIER = 'T1' THEN 1 ELSE 2 END;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_SUMMARY_QUERY]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_SUMMARY_QUERY]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        WITH SummaryRows AS
        (
            SELECT
                b.ImportId,
                TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
                TRY_CAST(b.[PRAN] AS bigint) AS Id,
                UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
                TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
                TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
                TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS [Current Valuation (Rs.)],
                TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
                ON t.ImportId = b.ImportId
               AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
               AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
        )
        SELECT
            s.PRAN,
            s.Id,
            s.DATA_TIER,
            s.[Statement To Date],
            s.[Total Contribution (Rs.)],
            s.[Current Valuation (Rs.)],
            s.[Gain/Loss (Rs.)],
            s.[Return on investment (XIRR)]
        FROM SummaryRows AS s
        INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS [Current Valuation (Rs.)],
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )
    SELECT
        s.PRAN,
        s.Id,
        s.DATA_TIER,
        s.[Statement To Date],
        s.[Total Contribution (Rs.)],
        s.[Current Valuation (Rs.)],
        s.[Gain/Loss (Rs.)],
        s.[Return on investment (XIRR)]
    FROM SummaryRows AS s
    INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN
    WHERE u.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_SUMMARY_QUERY_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   3. SP_SUMMARY_QUERY_NON
   ============================================================ */
CREATE   PROCEDURE [dbo].[SP_SUMMARY_QUERY_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH SummaryRows AS
        (
            SELECT
                b.ImportId,
                b.PRAN_BI AS PRAN,
                b.PRAN_BI AS Id,
                b.NORM_TIER_TYPE AS DATA_TIER,
                b.STATEMENT_TO_DATE AS [Statement To Date],
                CAST(b.TOTAL_CONTRIBUTION AS decimal(22, 2)) AS [Total Contribution (Rs.)],
                CAST(b.CURRENT_VALUATION  AS decimal(22, 2)) AS [Current Valuation (Rs.)],
                CAST(b.GAIN_LOSS          AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
                ON t.ImportId       = b.ImportId
               AND t.PRAN_BI        = b.PRAN_BI
               AND t.NORM_TIER_TYPE = b.NORM_TIER_TYPE
            WHERE b.ImportId = @ImportId
              AND b.NORM_TIER_TYPE = N'T1'
        )
        SELECT
            s.PRAN,
            s.Id,
            s.DATA_TIER,
            s.[Statement To Date],
            s.[Total Contribution (Rs.)],
            s.[Current Valuation (Rs.)],
            s.[Gain/Loss (Rs.)],
            s.[Return on investment (XIRR)]
        FROM SummaryRows AS s
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    ;WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS [Current Valuation (Rs.)],
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )
    SELECT
        s.PRAN,
        s.Id,
        s.DATA_TIER,
        s.[Statement To Date],
        s.[Total Contribution (Rs.)],
        s.[Current Valuation (Rs.)],
        s.[Gain/Loss (Rs.)],
        s.[Return on investment (XIRR)]
    FROM SummaryRows AS s
    INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN
    WHERE u.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_SUMMARY_QUERY_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_SUMMARY_QUERY_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        WITH SummaryRows AS
        (
            SELECT
                b.ImportId,
                TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
                TRY_CAST(b.[PRAN] AS bigint) AS Id,
                UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
                TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
                TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
                TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS [Current Valuation (Rs.)],
                TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
                ON t.ImportId = b.ImportId
               AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
               AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
        )
        SELECT
            s.PRAN,
            s.Id,
            s.DATA_TIER,
            s.[Statement To Date],
            s.[Total Contribution (Rs.)],
            s.[Current Valuation (Rs.)],
            s.[Gain/Loss (Rs.)],
            s.[Return on investment (XIRR)]
        FROM SummaryRows AS s
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS [Current Valuation (Rs.)],
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 AS b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 AS t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )
    SELECT
        s.PRAN,
        s.Id,
        s.DATA_TIER,
        s.[Statement To Date],
        s.[Total Contribution (Rs.)],
        s.[Current Valuation (Rs.)],
        s.[Gain/Loss (Rs.)],
        s.[Return on investment (XIRR)]
    FROM SummaryRows AS s
    INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN
    WHERE u.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_SUMMARY_QUERYT2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[SP_SUMMARY_QUERYT2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH SummaryRows AS
        (
            SELECT
                b.ImportId,
                TRY_CAST(b.[PRAN] AS bigint) AS Id,
                CASE
                    WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T1', '1', 'TIER1', 'TIERI') THEN 'T1'
                    WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T2', '2', 'TIER2', 'TIERII') THEN 'T2'
                    ELSE UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
                END AS DATA_TIER,
                TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS INVDate,
                TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TotalContribution,
                TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS HoldingValue,
                TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS Interest,
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS XIRR
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 t
                ON t.ImportId = b.ImportId
               AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
               AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
        )

        SELECT
            CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId,
            CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId_STR,
            s.Id,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
            s.DATA_TIER AS T_STR,
            s.INVDate,
            s.HoldingValue,
            s.TotalContribution,
            s.Interest,
            s.XIRR
        FROM SummaryRows s
        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.Id
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.Id
           AND gsi.Category = N'SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY 
            s.Id,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ NORMAL BLOCK
    ------------------------------------------------------------------
    ;WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            CASE
                WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T1', '1', 'TIER1', 'TIERI') THEN 'T1'
                WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T2', '2', 'TIER2', 'TIERII') THEN 'T2'
                ELSE UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            END AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS INVDate,
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TotalContribution,
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS HoldingValue,
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS Interest,
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS XIRR
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )

    SELECT
        CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId,
        CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId_STR,
        s.Id,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
        s.DATA_TIER AS T_STR,
        s.INVDate,
        s.HoldingValue,
        s.TotalContribution,
        s.Interest,
        s.XIRR
    FROM SummaryRows s
    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.Id
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR s.Id = @Pran)
      AND (@StartPran IS NULL OR s.Id >= @StartPran)
      AND (@EndPran IS NULL OR s.Id <= @EndPran)
    ORDER BY 
        s.Id,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_SUMMARY_QUERYT2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[SP_SUMMARY_QUERYT2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH SummaryRows AS
        (
            SELECT
                b.ImportId,
                TRY_CAST(b.[PRAN] AS bigint) AS Id,
                CASE
                    WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T1', '1', 'TIER1', 'TIERI') THEN 'T1'
                    WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T2', '2', 'TIER2', 'TIERII') THEN 'T2'
                    ELSE UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
                END AS DATA_TIER,
                TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS INVDate,
                TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TotalContribution,
                TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS HoldingValue,
                TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS Interest,
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS XIRR
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 t
                ON t.ImportId = b.ImportId
               AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
               AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
        )

        SELECT
            CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId,
            CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId_STR,
            s.Id,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
            s.DATA_TIER AS T_STR,
            s.INVDate,
            s.HoldingValue,
            s.TotalContribution,
            s.Interest,
            s.XIRR
        FROM SummaryRows s
        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.Id
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.Id
           AND gsi.Category = N'NON_SUBSCRIBER'
        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY 
            s.Id,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ NORMAL BLOCK
    ------------------------------------------------------------------
    ;WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            CASE
                WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T1', '1', 'TIER1', 'TIERI') THEN 'T1'
                WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T2', '2', 'TIER2', 'TIERII') THEN 'T2'
                ELSE UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            END AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS INVDate,
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TotalContribution,
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS HoldingValue,
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS Interest,
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS XIRR
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )

    SELECT
        CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId,
        CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId_STR,
        s.Id,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
        s.DATA_TIER AS T_STR,
        s.INVDate,
        s.HoldingValue,
        s.TotalContribution,
        s.Interest,
        s.XIRR
    FROM SummaryRows s
    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.Id
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR s.Id = @Pran)
      AND (@StartPran IS NULL OR s.Id >= @StartPran)
      AND (@EndPran IS NULL OR s.Id <= @EndPran)
    ORDER BY 
        s.Id,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_SUMMARY_QUERYT2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[SP_SUMMARY_QUERYT2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH SummaryRows AS
        (
            SELECT
                b.ImportId,
                TRY_CAST(b.[PRAN] AS bigint) AS Id,
                CASE
                    WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T1', '1', 'TIER1', 'TIERI') THEN 'T1'
                    WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T2', '2', 'TIER2', 'TIERII') THEN 'T2'
                    ELSE UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
                END AS DATA_TIER,
                TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS INVDate,
                TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TotalContribution,
                TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS HoldingValue,
                TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS Interest,
                TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS XIRR
            FROM dbo.INVESTMENT_DETAILS_BLOCK1 b
            LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 t
                ON t.ImportId = b.ImportId
               AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
               AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
        )

        SELECT
            CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId,
            CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId_STR,
            s.Id,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
            s.DATA_TIER AS T_STR,
            s.INVDate,
            s.HoldingValue,
            s.TotalContribution,
            s.Interest,
            s.XIRR
        FROM SummaryRows s
        INNER JOIN dbo.vw_State_T2SchemeUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.Id
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.Id
           AND gsi.Category = N'SCHEME'
        WHERE u.ImportId = @ImportId
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY 
            s.Id,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ NORMAL BLOCK
    ------------------------------------------------------------------
    ;WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS Id,
            CASE
                WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T1', '1', 'TIER1', 'TIERI') THEN 'T1'
                WHEN UPPER(REPLACE(LTRIM(RTRIM(b.[TIER_TYPE])), ' ', '')) IN ('T2', '2', 'TIER2', 'TIERII') THEN 'T2'
                ELSE UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
            END AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS INVDate,
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS TotalContribution,
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS HoldingValue,
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS Interest,
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS XIRR
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )

    SELECT
        CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId,
        CONCAT(ISNULL(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), ''), CAST(s.Id AS nvarchar(20)), s.DATA_TIER) AS SId_STR,
        s.Id,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
        s.DATA_TIER AS T_STR,
        s.INVDate,
        s.HoldingValue,
        s.TotalContribution,
        s.Interest,
        s.XIRR
    FROM SummaryRows s
    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.Id
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR s.Id = @Pran)
      AND (@StartPran IS NULL OR s.Id >= @StartPran)
      AND (@EndPran IS NULL OR s.Id <= @EndPran)
    ORDER BY 
        s.Id,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_T1_NON_SUBSCRIBER_REPORT]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   3. SP_T1_NON_SUBSCRIBER_REPORT - row-window branch now reads the
   snapshot table instead of the universe view.
   ============================================================ */
CREATE   PROCEDURE [dbo].[SP_T1_NON_SUBSCRIBER_REPORT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* Row-window branch: read from the per-import snapshot. */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        /* If the snapshot is empty for some reason (e.g. caller forgot to
           refresh it), fall through to the universe view so the report
           still produces correct output - just slower. */
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_UniverseSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                u.SID,
                CONCAT(
                    CAST(s.RowNo AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,
                u.[ImagePath] AS ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,
                s.RowNo AS [ROW],
                u.ImportId,
                u.PRAN_BI AS PRAN,
                u.PRAN_BI AS Id,
                u.[Tier-1 Status] AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,
                u.[Generation Date] AS PRANDATE,
                u.[Investment Choice] AS SCHEMESETUP,
                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,
                u.[Address],
                u.[DDO Reg No] AS DDO_REG_NO,
                u.[DDO Office Name] AS DDONAME,
                u.[PAO Reg. No] AS PAO_REG_NO,
                u.[PAO Name] AS PAONAME,
                u.[IFA Status] AS F23,
                u.[pao_gov_type] AS F24,
                u.[pao_type] AS F25,
                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,
                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB] AS DOB,
                u.[Tier-1 Virtual Account status] AS T1VAS,
                u.[Tier-2 Virtual Account status] AS T2VAS,
                u.[UPS Status] AS T
            FROM dbo.State_GlobalSortIndex AS s
            INNER JOIN dbo.State_T1NonSub_UniverseSnapshot AS u
                ON u.ImportId = s.ImportId
               AND u.PRAN_BI  = s.PRAN
            WHERE s.ImportId = @ImportId
              AND s.TierNo   = 1
              AND s.Category = N'NON_SUBSCRIBER'
              AND s.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.RowNo;
            RETURN;
        END;

        /* Snapshot empty -> safe fallback via the rewritten view. */
        SELECT
            u.SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            u.[ImagePath] AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,
            u.[Address],
            u.[DDO Reg No] AS DDO_REG_NO,
            u.[DDO Office Name] AS DDONAME,
            u.[PAO Reg. No] AS PAO_REG_NO,
            u.[PAO Name] AS PAONAME,
            u.[IFA Status] AS F23,
            u.[pao_gov_type] AS F24,
            u.[pao_type] AS F25,
            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,
            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB] AS DOB,
            u.[Tier-1 Virtual Account status] AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,
            u.[UPS Status] AS T
        FROM dbo.State_GlobalSortIndex AS s
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo   = 1
          AND s.Category = N'NON_SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    /* Original non-window branch: single PRAN or PRAN range. */
    SELECT
        u.SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        u.[ImagePath] AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS Id,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        u.[Subscriber First Name] AS NAME,
        u.[Subscriber Middle Name] AS NAME1,
        u.[Subscriber Last Name] AS NAME2,
        u.[Address],
        u.[DDO Reg No] AS DDO_REG_NO,
        u.[DDO Office Name] AS DDONAME,
        u.[PAO Reg. No] AS PAO_REG_NO,
        u.[PAO Name] AS PAONAME,
        u.[IFA Status] AS F23,
        u.[pao_gov_type] AS F24,
        u.[pao_type] AS F25,
        u.[Language Flag] AS F26,
        u.[Subscriber Hindi First Name] AS F27,
        u.[Subscriber Hindi Middle Name] AS F28,
        u.[Subscriber Hindi Last Name] AS F29,
        u.[Subscriber Mobile Number] AS MOBILE,
        u.[Subscriber e-mail ID] AS EMAIL,
        u.[DOB] AS DOB,
        u.[Tier-1 Virtual Account status] AS T1VAS,
        u.[Tier-2 Virtual Account status] AS T2VAS,
        u.[UPS Status] AS T
    FROM dbo.vw_State_T1NonSubscriberUniverse AS u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY u.SID;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_T1_SCHEME_SUBSCRIBER_REPORT]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_T1_SCHEME_SUBSCRIBER_REPORT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* Batch path: exact global sort slice (same PRAN set as usp_GetStateT1SubscriberBatch). */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            u.SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            u.[ImagePath] AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            CONCAT_WS(' ',
    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
) AS NAME,
            u.[Address],
            u.[DDO Reg No] AS DDO_REG_NO,
            u.[DDO Office Name] AS DDONAME,
            u.[PAO Reg. No] AS PAO_REG_NO,
            u.[PAO Name] AS PAONAME,
            u.[IFA Status] AS F23,
            u.[pao_gov_type] AS F24,
            u.[pao_type] AS F25,
            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,
            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB] AS DOB,
            u.[Tier-1 Virtual Account status] AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,
            u.[UPS Status] AS T
        FROM dbo.State_GlobalSortIndex AS s
        INNER JOIN dbo.vw_State_T1SchemeUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo = 1
          AND s.Category = N'SCHEME'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    /* Original behaviour: single PRAN or PRAN range (no row window). */
    SELECT
        u.SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        u.[ImagePath] AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS Id,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        u.[Subscriber First Name] AS NAME,
        u.[Subscriber Middle Name] AS NAME1,
        u.[Subscriber Last Name] AS NAME2,
        u.[Address],
        u.[DDO Reg No] AS DDO_REG_NO,
        u.[DDO Office Name] AS DDONAME,
        u.[PAO Reg. No] AS PAO_REG_NO,
        u.[PAO Name] AS PAONAME,
        u.[IFA Status] AS F23,
        u.[pao_gov_type] AS F24,
        u.[pao_type] AS F25,
        u.[Language Flag] AS F26,
        u.[Subscriber Hindi First Name] AS F27,
        u.[Subscriber Hindi Middle Name] AS F28,
        u.[Subscriber Hindi Last Name] AS F29,
        u.[Subscriber Mobile Number] AS MOBILE,
        u.[Subscriber e-mail ID] AS EMAIL,
        u.[DOB] AS DOB,
        u.[Tier-1 Virtual Account status] AS T1VAS,
        u.[Tier-2 Virtual Account status] AS T2VAS,
        u.[UPS Status] AS T
    FROM dbo.vw_State_T1SchemeUniverse AS u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY u.SID;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_T1_SUBSCRIBER_REPORT]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_T1_SUBSCRIBER_REPORT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* Batch path: exact global sort slice (same PRAN set as usp_GetStateT1SubscriberBatch). */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT
            u.SID,
            CONCAT(
                CAST(s.RowNo AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,
            u.[ImagePath] AS ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,
            s.RowNo AS [ROW],
            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,
            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,
            u.[Generation Date] AS PRANDATE,
            u.[Investment Choice] AS SCHEMESETUP,
            u.[Subscriber First Name] AS NAME,
            u.[Subscriber Middle Name] AS NAME1,
            u.[Subscriber Last Name] AS NAME2,
            u.[Address],
            u.[DDO Reg No] AS DDO_REG_NO,
            u.[DDO Office Name] AS DDONAME,
            u.[PAO Reg. No] AS PAO_REG_NO,
            u.[PAO Name] AS PAONAME,
            u.[IFA Status] AS F23,
            u.[pao_gov_type] AS F24,
            u.[pao_type] AS F25,
            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,
            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB] AS DOB,
            u.[Tier-1 Virtual Account status] AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,
            u.[UPS Status] AS T
        FROM dbo.State_GlobalSortIndex AS s
        INNER JOIN dbo.vw_State_T1SubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.TierNo = 1
          AND s.Category = N'SUBSCRIBER'
          AND s.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.RowNo;
        RETURN;
    END;

    /* Original behaviour: single PRAN or PRAN range (no row window). */
    SELECT
        u.SID,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS RW,
        u.[ImagePath] AS ImagePath,
        CAST('' AS nvarchar(260)) AS PRANPATH,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN) AS [ROW],
        u.ImportId,
        u.PRAN,
        u.PRAN AS Id,
        u.[Tier-1 Status] AS ACTIVE,
        u.[Tier-2 Status] AS ACTIVE1,
        u.[Tier-2 Tax Saver Status] AS T2TSS,
        u.[Generation Date] AS PRANDATE,
        u.[Investment Choice] AS SCHEMESETUP,
        CONCAT_WS(' ',
    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
) AS NAME,
        u.[Address],
        u.[DDO Reg No] AS DDO_REG_NO,
        u.[DDO Office Name] AS DDONAME,
        u.[PAO Reg. No] AS PAO_REG_NO,
        u.[PAO Name] AS PAONAME,
        u.[IFA Status] AS F23,
        u.[pao_gov_type] AS F24,
        u.[pao_type] AS F25,
        u.[Language Flag] AS F26,
        u.[Subscriber Hindi First Name] AS F27,
        u.[Subscriber Hindi Middle Name] AS F28,
        u.[Subscriber Hindi Last Name] AS F29,
        u.[Subscriber Mobile Number] AS MOBILE,
        u.[Subscriber e-mail ID] AS EMAIL,
        u.[DOB] AS DOB,
        u.[Tier-1 Virtual Account status] AS T1VAS,
        u.[Tier-2 Virtual Account status] AS T2VAS,
        u.[UPS Status] AS T
    FROM dbo.vw_State_T1SubscriberUniverse AS u
    WHERE u.ImportId = @ImportId
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY u.SID;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_T2_NON_SUBSCRIBER_REPORT]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_T2_NON_SUBSCRIBER_REPORT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* Batch path: global sort slice (same PRAN set as usp_GetStateT2NonSubscriberBatch). */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH BaseData AS
        (
            SELECT
                u.*,
                s.RowNo AS RN,
                off.T1_GENERATION_DATE,
                off.T2_GENERATION_DATE,
                off.T1_INVESTMENT_CHOICE,
                off.T2_INVESTMENT_CHOICE,
                off.T1_DDO_REG_NO,
                off.T2_DDO_REG_NO,
                off.T1_DDO_OFFICE_NAME,
                off.T2_DDO_OFFICE_NAME,
                off.T1_PAO_REG_NO,
                off.T2_PAO_REG_NO,
                off.T1_PAO_NAME,
                off.T2_PAO_NAME,
                off.T1_IFA_STATUS,
                off.T2_IFA_STATUS,
                off.T1_PAO_GOV_TYPE,
                off.T2_PAO_GOV_TYPE,
                off.T1_PAO_TYPE,
                off.T2_PAO_TYPE,
                off.T1_TIER1_VIRTUAL_ACCOUNT_STATUS,
                off.T2_TIER2_VIRTUAL_ACCOUNT_STATUS
            FROM dbo.vw_State_T2NonSubscriberUniverse AS u
            INNER JOIN dbo.State_GlobalSortIndex AS s
                ON s.ImportId = u.ImportId
               AND s.PRAN = u.PRAN
            LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS off
                ON off.ImportId = u.ImportId
               AND off.PRAN = u.PRAN
            WHERE s.ImportId = @ImportId
              AND s.TierNo = 2
              AND s.Category = N'NON_SUBSCRIBER'
              AND s.RowNo BETWEEN @StartRow AND @EndRow
        )
        SELECT *
        FROM
        (
            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                u.[Tier-1 Status] AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                COALESCE(u.T1_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
                COALESCE(u.T1_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                COALESCE(u.T1_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
                COALESCE(u.T1_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

                COALESCE(u.T1_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
                COALESCE(u.T1_PAO_NAME, u.[PAO Name]) AS PAONAME,

                COALESCE(u.T1_IFA_STATUS, u.[IFA Status]) AS F23,
                COALESCE(u.T1_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
                COALESCE(u.T1_PAO_TYPE, u.[pao_type]) AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                COALESCE(u.T1_TIER1_VIRTUAL_ACCOUNT_STATUS, u.[Tier-1 Virtual Account status]) AS T1VAS,
                u.[Tier-2 Virtual Account status] AS T2VAS,

                'T1' AS T,
                'T1' AS T_STR

            FROM BaseData u

            UNION ALL

            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                NULL AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                COALESCE(u.T2_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
                COALESCE(u.T2_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                COALESCE(u.T2_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
                COALESCE(u.T2_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

                COALESCE(u.T2_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
                COALESCE(u.T2_PAO_NAME, u.[PAO Name]) AS PAONAME,

                COALESCE(u.T2_IFA_STATUS, u.[IFA Status]) AS F23,
                COALESCE(u.T2_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
                COALESCE(u.T2_PAO_TYPE, u.[pao_type]) AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                u.[Tier-1 Virtual Account status] AS T1VAS,
                COALESCE(u.T2_TIER2_VIRTUAL_ACCOUNT_STATUS, u.[Tier-2 Virtual Account status]) AS T2VAS,

                'T2' AS T,
                'T2' AS T_STR

            FROM BaseData u
        ) AS FinalData
        ORDER BY
            FinalData.[ROW],
            FinalData.PRAN,
            CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    /* PRAN / range path: use global RowNo when index exists (pincode, then PRAN). */
    ;WITH BaseData AS
    (
        SELECT
            u.*,
            COALESCE(
                s.RowNo,
                ROW_NUMBER() OVER (
                    ORDER BY
                        CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                        u.PRAN
                )
            ) AS RN,
            off.T1_GENERATION_DATE,
            off.T2_GENERATION_DATE,
            off.T1_INVESTMENT_CHOICE,
            off.T2_INVESTMENT_CHOICE,
            off.T1_DDO_REG_NO,
            off.T2_DDO_REG_NO,
            off.T1_DDO_OFFICE_NAME,
            off.T2_DDO_OFFICE_NAME,
            off.T1_PAO_REG_NO,
            off.T2_PAO_REG_NO,
            off.T1_PAO_NAME,
            off.T2_PAO_NAME,
            off.T1_IFA_STATUS,
            off.T2_IFA_STATUS,
            off.T1_PAO_GOV_TYPE,
            off.T2_PAO_GOV_TYPE,
            off.T1_PAO_TYPE,
            off.T2_PAO_TYPE,
            off.T1_TIER1_VIRTUAL_ACCOUNT_STATUS,
            off.T2_TIER2_VIRTUAL_ACCOUNT_STATUS
        FROM dbo.vw_State_T2NonSubscriberUniverse u
        LEFT JOIN dbo.State_GlobalSortIndex s
            ON s.ImportId = u.ImportId
           AND s.PRAN = u.PRAN
           AND s.TierNo = 2
           AND s.Category = N'NON_SUBSCRIBER'
        LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS off
            ON off.ImportId = u.ImportId
           AND off.PRAN = u.PRAN
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    )
    SELECT *
    FROM
    (
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            COALESCE(u.T1_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
            COALESCE(u.T1_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            COALESCE(u.T1_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
            COALESCE(u.T1_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

            COALESCE(u.T1_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
            COALESCE(u.T1_PAO_NAME, u.[PAO Name]) AS PAONAME,

            COALESCE(u.T1_IFA_STATUS, u.[IFA Status]) AS F23,
            COALESCE(u.T1_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
            COALESCE(u.T1_PAO_TYPE, u.[pao_type]) AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            COALESCE(u.T1_TIER1_VIRTUAL_ACCOUNT_STATUS, u.[Tier-1 Virtual Account status]) AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T1' AS T,
            'T1' AS T_STR

        FROM BaseData u

        UNION ALL

        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            NULL AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            COALESCE(u.T2_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
            COALESCE(u.T2_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            u.[DDO Reg No] AS DDO_REG_NO,
            u.[DDO Office Name] AS DDONAME,

            u.[PAO Reg. No] AS PAO_REG_NO,
            u.[PAO Name] AS PAONAME,

            u.[IFA Status] AS F23,
            u.[pao_gov_type] AS F24,
            u.[pao_type] AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            NULL AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T2' AS T,
            'T2' AS T_STR

        FROM BaseData u
    ) AS FinalData
    ORDER BY
        FinalData.[ROW],
        FinalData.PRAN,
        CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_T2_SCHEME_REPORT]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_T2_SCHEME_REPORT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* Batch path: global sort slice (same PRAN set as usp_GetStateT2NonSubscriberBatch). */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH BaseData AS
        (
            SELECT
                u.*,
                s.RowNo AS RN,
                off.T1_GENERATION_DATE,
                off.T2_GENERATION_DATE,
                off.T1_INVESTMENT_CHOICE,
                off.T2_INVESTMENT_CHOICE,
                off.T1_DDO_REG_NO,
                off.T2_DDO_REG_NO,
                off.T1_DDO_OFFICE_NAME,
                off.T2_DDO_OFFICE_NAME,
                off.T1_PAO_REG_NO,
                off.T2_PAO_REG_NO,
                off.T1_PAO_NAME,
                off.T2_PAO_NAME,
                off.T1_IFA_STATUS,
                off.T2_IFA_STATUS,
                off.T1_PAO_GOV_TYPE,
                off.T2_PAO_GOV_TYPE,
                off.T1_PAO_TYPE,
                off.T2_PAO_TYPE,
                off.T1_TIER1_VIRTUAL_ACCOUNT_STATUS,
                off.T2_TIER2_VIRTUAL_ACCOUNT_STATUS
            FROM dbo.vw_State_T2SchemeUniverse AS u
            INNER JOIN dbo.State_GlobalSortIndex AS s
                ON s.ImportId = u.ImportId
               AND s.PRAN = u.PRAN
            LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS off
                ON off.ImportId = u.ImportId
               AND off.PRAN = u.PRAN
            WHERE s.ImportId = @ImportId
              AND s.TierNo = 2
              AND s.Category = N'SCHEME'
              AND s.RowNo BETWEEN @StartRow AND @EndRow
        )
        SELECT *
        FROM
        (
            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                u.[Tier-1 Status] AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                COALESCE(u.T1_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
                COALESCE(u.T1_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                COALESCE(u.T1_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
                COALESCE(u.T1_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

                COALESCE(u.T1_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
                COALESCE(u.T1_PAO_NAME, u.[PAO Name]) AS PAONAME,

                COALESCE(u.T1_IFA_STATUS, u.[IFA Status]) AS F23,
                COALESCE(u.T1_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
                COALESCE(u.T1_PAO_TYPE, u.[pao_type]) AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                COALESCE(u.T1_TIER1_VIRTUAL_ACCOUNT_STATUS, u.[Tier-1 Virtual Account status]) AS T1VAS,
                u.[Tier-2 Virtual Account status] AS T2VAS,

                'T1' AS T,
                'T1' AS T_STR

            FROM BaseData u

            UNION ALL

            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                NULL AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                COALESCE(u.T2_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
                COALESCE(u.T2_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                COALESCE(u.T2_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
                COALESCE(u.T2_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

                COALESCE(u.T2_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
                COALESCE(u.T2_PAO_NAME, u.[PAO Name]) AS PAONAME,

                COALESCE(u.T2_IFA_STATUS, u.[IFA Status]) AS F23,
                COALESCE(u.T2_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
                COALESCE(u.T2_PAO_TYPE, u.[pao_type]) AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                u.[Tier-1 Virtual Account status] AS T1VAS,
                COALESCE(u.T2_TIER2_VIRTUAL_ACCOUNT_STATUS, u.[Tier-2 Virtual Account status]) AS T2VAS,

                'T2' AS T,
                'T2' AS T_STR

            FROM BaseData u
        ) AS FinalData
        ORDER BY
            FinalData.[ROW],
            FinalData.PRAN,
            CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    /* PRAN / range path: use global RowNo when index exists (pincode, then PRAN). */
    ;WITH BaseData AS
    (
        SELECT
            u.*,
            COALESCE(
                s.RowNo,
                ROW_NUMBER() OVER (
                    ORDER BY
                        CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                        u.PRAN
                )
            ) AS RN,
            off.T1_GENERATION_DATE,
            off.T2_GENERATION_DATE,
            off.T1_INVESTMENT_CHOICE,
            off.T2_INVESTMENT_CHOICE,
            off.T1_DDO_REG_NO,
            off.T2_DDO_REG_NO,
            off.T1_DDO_OFFICE_NAME,
            off.T2_DDO_OFFICE_NAME,
            off.T1_PAO_REG_NO,
            off.T2_PAO_REG_NO,
            off.T1_PAO_NAME,
            off.T2_PAO_NAME,
            off.T1_IFA_STATUS,
            off.T2_IFA_STATUS,
            off.T1_PAO_GOV_TYPE,
            off.T2_PAO_GOV_TYPE,
            off.T1_PAO_TYPE,
            off.T2_PAO_TYPE,
            off.T1_TIER1_VIRTUAL_ACCOUNT_STATUS,
            off.T2_TIER2_VIRTUAL_ACCOUNT_STATUS
        FROM dbo.vw_State_T2SchemeUniverse u
        LEFT JOIN dbo.State_GlobalSortIndex s
            ON s.ImportId = u.ImportId
           AND s.PRAN = u.PRAN
           AND s.TierNo = 2
           AND s.Category = N'SCHEME'
        LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS off
            ON off.ImportId = u.ImportId
           AND off.PRAN = u.PRAN
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    )
    SELECT *
    FROM
    (
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            COALESCE(u.T1_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
            COALESCE(u.T1_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            COALESCE(u.T1_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
            COALESCE(u.T1_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

            COALESCE(u.T1_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
            COALESCE(u.T1_PAO_NAME, u.[PAO Name]) AS PAONAME,

            COALESCE(u.T1_IFA_STATUS, u.[IFA Status]) AS F23,
            COALESCE(u.T1_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
            COALESCE(u.T1_PAO_TYPE, u.[pao_type]) AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            COALESCE(u.T1_TIER1_VIRTUAL_ACCOUNT_STATUS, u.[Tier-1 Virtual Account status]) AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T1' AS T,
            'T1' AS T_STR

        FROM BaseData u

        UNION ALL

        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            NULL AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            COALESCE(u.T2_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
            COALESCE(u.T2_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            u.[DDO Reg No] AS DDO_REG_NO,
            u.[DDO Office Name] AS DDONAME,

            u.[PAO Reg. No] AS PAO_REG_NO,
            u.[PAO Name] AS PAONAME,

            u.[IFA Status] AS F23,
            u.[pao_gov_type] AS F24,
            u.[pao_type] AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            NULL AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T2' AS T,
            'T2' AS T_STR

        FROM BaseData u
    ) AS FinalData
    ORDER BY
        FinalData.[ROW],
        FinalData.PRAN,
        CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_T2_SUBSCRIBER_REPORT]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_T2_SUBSCRIBER_REPORT]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    /* Batch path: global sort slice (same PRAN set as usp_GetStateT2NonSubscriberBatch). */
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        ;WITH BaseData AS
        (
            SELECT
                u.*,
                s.RowNo AS RN,
                off.T1_GENERATION_DATE,
                off.T2_GENERATION_DATE,
                off.T1_INVESTMENT_CHOICE,
                off.T2_INVESTMENT_CHOICE,
                off.T1_DDO_REG_NO,
                off.T2_DDO_REG_NO,
                off.T1_DDO_OFFICE_NAME,
                off.T2_DDO_OFFICE_NAME,
                off.T1_PAO_REG_NO,
                off.T2_PAO_REG_NO,
                off.T1_PAO_NAME,
                off.T2_PAO_NAME,
                off.T1_IFA_STATUS,
                off.T2_IFA_STATUS,
                off.T1_PAO_GOV_TYPE,
                off.T2_PAO_GOV_TYPE,
                off.T1_PAO_TYPE,
                off.T2_PAO_TYPE,
                off.T1_TIER1_VIRTUAL_ACCOUNT_STATUS,
                off.T2_TIER2_VIRTUAL_ACCOUNT_STATUS
            FROM dbo.vw_State_T2SubscriberUniverse AS u
            INNER JOIN dbo.State_GlobalSortIndex AS s
                ON s.ImportId = u.ImportId
               AND s.PRAN = u.PRAN
            LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS off
                ON off.ImportId = u.ImportId
               AND off.PRAN = u.PRAN
            WHERE s.ImportId = @ImportId
              AND s.TierNo = 2
              AND s.Category = N'SUBSCRIBER'
              AND s.RowNo BETWEEN @StartRow AND @EndRow
        )
        SELECT *
        FROM
        (
            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T1'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                u.[Tier-1 Status] AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                COALESCE(u.T1_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
                COALESCE(u.T1_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                COALESCE(u.T1_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
                COALESCE(u.T1_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

                COALESCE(u.T1_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
                COALESCE(u.T1_PAO_NAME, u.[PAO Name]) AS PAONAME,

                COALESCE(u.T1_IFA_STATUS, u.[IFA Status]) AS F23,
                COALESCE(u.T1_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
                COALESCE(u.T1_PAO_TYPE, u.[pao_type]) AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                COALESCE(u.T1_TIER1_VIRTUAL_ACCOUNT_STATUS, u.[Tier-1 Virtual Account status]) AS T1VAS,
                u.[Tier-2 Virtual Account status] AS T2VAS,

                'T1' AS T,
                'T1' AS T_STR

            FROM BaseData u

            UNION ALL

            SELECT
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId,
                CONCAT(
                    CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                    CAST(u.PRAN AS nvarchar(20)),
                    'T2'
                ) AS SId_STR,

                CONCAT(
                    CAST(u.RN AS nvarchar(20)),
                    ' / ',
                    ISNULL(u.[DDO Reg No], ''),
                    ' / ',
                    ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
                ) AS RW,

                u.ImagePath,
                CAST('' AS nvarchar(260)) AS PRANPATH,

                u.RN AS [ROW],

                u.ImportId,
                u.PRAN,
                u.PRAN AS Id,

                NULL AS ACTIVE,
                u.[Tier-2 Status] AS ACTIVE1,
                u.[Tier-2 Tax Saver Status] AS T2TSS,

                COALESCE(u.T2_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
                COALESCE(u.T2_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

                CONCAT_WS(' ',
                    NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                    NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
                ) AS NAME,

                u.[Address],

                COALESCE(u.T2_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
                COALESCE(u.T2_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

                COALESCE(u.T2_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
                COALESCE(u.T2_PAO_NAME, u.[PAO Name]) AS PAONAME,

                COALESCE(u.T2_IFA_STATUS, u.[IFA Status]) AS F23,
                COALESCE(u.T2_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
                COALESCE(u.T2_PAO_TYPE, u.[pao_type]) AS F25,

                u.[Language Flag] AS F26,
                u.[Subscriber Hindi First Name] AS F27,
                u.[Subscriber Hindi Middle Name] AS F28,
                u.[Subscriber Hindi Last Name] AS F29,

                u.[Subscriber Mobile Number] AS MOBILE,
                u.[Subscriber e-mail ID] AS EMAIL,
                u.[DOB],

                u.[Tier-1 Virtual Account status] AS T1VAS,
                COALESCE(u.T2_TIER2_VIRTUAL_ACCOUNT_STATUS, u.[Tier-2 Virtual Account status]) AS T2VAS,

                'T2' AS T,
                'T2' AS T_STR

            FROM BaseData u
        ) AS FinalData
        ORDER BY
            FinalData.[ROW],
            FinalData.PRAN,
            CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    /* PRAN / range path: use global RowNo when index exists (pincode, then PRAN). */
    ;WITH BaseData AS
    (
        SELECT
            u.*,
            COALESCE(
                s.RowNo,
                ROW_NUMBER() OVER (
                    ORDER BY
                        CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                        u.PRAN
                )
            ) AS RN,
            off.T1_GENERATION_DATE,
            off.T2_GENERATION_DATE,
            off.T1_INVESTMENT_CHOICE,
            off.T2_INVESTMENT_CHOICE,
            off.T1_DDO_REG_NO,
            off.T2_DDO_REG_NO,
            off.T1_DDO_OFFICE_NAME,
            off.T2_DDO_OFFICE_NAME,
            off.T1_PAO_REG_NO,
            off.T2_PAO_REG_NO,
            off.T1_PAO_NAME,
            off.T2_PAO_NAME,
            off.T1_IFA_STATUS,
            off.T2_IFA_STATUS,
            off.T1_PAO_GOV_TYPE,
            off.T2_PAO_GOV_TYPE,
            off.T1_PAO_TYPE,
            off.T2_PAO_TYPE,
            off.T1_TIER1_VIRTUAL_ACCOUNT_STATUS,
            off.T2_TIER2_VIRTUAL_ACCOUNT_STATUS
        FROM dbo.vw_State_T2SubscriberUniverse u
        LEFT JOIN dbo.State_GlobalSortIndex s
            ON s.ImportId = u.ImportId
           AND s.PRAN = u.PRAN
           AND s.TierNo = 2
           AND s.Category = N'SUBSCRIBER'
        LEFT JOIN dbo.vw_State_PranMaster_TierOfficePivot AS off
            ON off.ImportId = u.ImportId
           AND off.PRAN = u.PRAN
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    )
    SELECT *
    FROM
    (
        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T1'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            u.[Tier-1 Status] AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            COALESCE(u.T1_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
            COALESCE(u.T1_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            COALESCE(u.T1_DDO_REG_NO, u.[DDO Reg No]) AS DDO_REG_NO,
            COALESCE(u.T1_DDO_OFFICE_NAME, u.[DDO Office Name]) AS DDONAME,

            COALESCE(u.T1_PAO_REG_NO, u.[PAO Reg. No]) AS PAO_REG_NO,
            COALESCE(u.T1_PAO_NAME, u.[PAO Name]) AS PAONAME,

            COALESCE(u.T1_IFA_STATUS, u.[IFA Status]) AS F23,
            COALESCE(u.T1_PAO_GOV_TYPE, u.[pao_gov_type]) AS F24,
            COALESCE(u.T1_PAO_TYPE, u.[pao_type]) AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            COALESCE(u.T1_TIER1_VIRTUAL_ACCOUNT_STATUS, u.[Tier-1 Virtual Account status]) AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T1' AS T,
            'T1' AS T_STR

        FROM BaseData u

        UNION ALL

        SELECT
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId,
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(u.PRAN AS nvarchar(20)),
                'T2'
            ) AS SId_STR,

            CONCAT(
                CAST(u.RN AS nvarchar(20)),
                ' / ',
                ISNULL(u.[DDO Reg No], ''),
                ' / ',
                ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
            ) AS RW,

            u.ImagePath,
            CAST('' AS nvarchar(260)) AS PRANPATH,

            u.RN AS [ROW],

            u.ImportId,
            u.PRAN,
            u.PRAN AS Id,

            NULL AS ACTIVE,
            u.[Tier-2 Status] AS ACTIVE1,
            u.[Tier-2 Tax Saver Status] AS T2TSS,

            COALESCE(u.T2_GENERATION_DATE, u.[Generation Date]) AS PRANDATE,
            COALESCE(u.T2_INVESTMENT_CHOICE, u.[Investment Choice]) AS SCHEMESETUP,

            CONCAT_WS(' ',
                NULLIF(LTRIM(RTRIM(u.[Subscriber First Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Middle Name])), ''),
                NULLIF(LTRIM(RTRIM(u.[Subscriber Last Name])), '')
            ) AS NAME,

            u.[Address],

            u.[DDO Reg No] AS DDO_REG_NO,
            u.[DDO Office Name] AS DDONAME,

            u.[PAO Reg. No] AS PAO_REG_NO,
            u.[PAO Name] AS PAONAME,

            u.[IFA Status] AS F23,
            u.[pao_gov_type] AS F24,
            u.[pao_type] AS F25,

            u.[Language Flag] AS F26,
            u.[Subscriber Hindi First Name] AS F27,
            u.[Subscriber Hindi Middle Name] AS F28,
            u.[Subscriber Hindi Last Name] AS F29,

            u.[Subscriber Mobile Number] AS MOBILE,
            u.[Subscriber e-mail ID] AS EMAIL,
            u.[DOB],

            NULL AS T1VAS,
            u.[Tier-2 Virtual Account status] AS T2VAS,

            'T2' AS T,
            'T2' AS T_STR

        FROM BaseData u
    ) AS FinalData
    ORDER BY
        FinalData.[ROW],
        FinalData.PRAN,
        CASE WHEN FinalData.T = 'T1' THEN 1 ELSE 2 END;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_THIRD_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_THIRD_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SUBSCRIBER'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 3
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SubscriberUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 3
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_THIRD_SCHEME_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   9. SP_THIRD_SCHEME_NON  (ROW_NO = 3)
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[SP_THIRD_SCHEME_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        IF EXISTS
        (
            SELECT 1
            FROM dbo.State_T1NonSub_SchemeSnapshot
            WHERE ImportId = @ImportId
        )
        BEGIN
            SELECT
                s.ImportId,
                s.PRAN_BI AS PRAN,
                s.DATA_TIER,
                s.STATEMENT_TO_DATE,
                s.SCHEME_NAME,
                s.TOTAL_CONTRIBUTION,
                s.TOTAL_UNITS,
                s.LATEST_NAV,
                s.NAV_DATE,
                s.VALUE_AT_NAV,
                s.UNREALIZED_GAIN_LOSS,
                s.ALLOCATION,
                s.SCHEME_NO,
                s.SCHEME_COUNT,
                s.SCHEME_SOURCE,
                s.ROW_NO,
                s.rn
            FROM dbo.State_T1NonSub_SchemeSnapshot AS s
            INNER JOIN dbo.State_GlobalSortIndex AS gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.ROW_NO = 3
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
            ORDER BY s.PRAN_BI;
            RETURN;
        END;

        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN     = s.PRAN
           AND gsi.TierNo   = 1
           AND gsi.Category = N'NON_SUBSCRIBER'
        INNER JOIN dbo.vw_State_T1NonSubscriberUniverse AS u
            ON u.ImportId = s.ImportId
           AND u.PRAN_BI  = s.PRAN
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 3
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 3
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1NonSubscriberUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_THIRD_SCHEME_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[SP_THIRD_SCHEME_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT s.*
        FROM dbo.vw_State_SchemeSummary_Normalized AS s
        INNER JOIN dbo.State_GlobalSortIndex AS gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.TierNo = 1
           AND gsi.Category = N'SCHEME'
        WHERE s.ImportId = @ImportId
          AND s.DATA_TIER = N'T1'
          AND s.ROW_NO = 3
          AND EXISTS
          (
              SELECT 1
              FROM dbo.vw_State_T1SchemeUniverse AS u
              WHERE u.ImportId = s.ImportId
                AND u.PRAN = s.PRAN
          )
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ORDER BY s.PRAN;
        RETURN;
    END;

    SELECT *
    FROM dbo.vw_State_SchemeSummary_Normalized AS s
    WHERE s.ImportId = @ImportId
      AND s.DATA_TIER = N'T1'
      AND s.ROW_NO = 3
      AND EXISTS
      (
          SELECT 1
          FROM dbo.vw_State_T1SchemeUniverse AS u
          WHERE u.ImportId = s.ImportId
            AND u.PRAN = s.PRAN
      )
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_THIRD_SCHEMET2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_THIRD_SCHEMET2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 3
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 3
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_THIRD_SCHEMET2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_THIRD_SCHEMET2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'NON_SUBSCRIBER'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 3
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 3
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_THIRD_SCHEMET2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_THIRD_SCHEMET2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,      -- ✅ ADDED
    @EndRow int = NULL         -- ✅ ADDED
AS
BEGIN
    SET NOCOUNT ON;

    ------------------------------------------------------------------
    -- ✅ PAGINATION BLOCK
    ------------------------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT 
            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20))
            ) AS SId,

            CONCAT(
                CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
                CAST(s.PRAN AS nvarchar(20)),
                s.DATA_TIER
            ) AS SId_STR,

            s.PRAN AS Id,

            s.STATEMENT_TO_DATE AS INVDate,
            s.SCHEME_NAME AS Scheme,

            s.TOTAL_CONTRIBUTION AS TotalContribution,
            s.TOTAL_UNITS AS TotalUnits,
            s.LATEST_NAV AS NAV,

            s.NAV_DATE AS INVDate2,
            s.VALUE_AT_NAV AS HoldingValue,

            s.UNREALIZED_GAIN_LOSS AS Interest,

            CASE 
                WHEN s.DATA_TIER = 'T1' THEN 1
                ELSE 2
            END AS T,

            s.DATA_TIER AS T_STR,

            s.ALLOCATION,

            s.SCHEME_COUNT AS CT,

            s.ROW_NO AS ROW

        FROM dbo.vw_State_SchemeSummary_Normalized s

        INNER JOIN dbo.vw_State_T2SchemeUniverse u
            ON u.ImportId = s.ImportId
           AND u.PRAN = s.PRAN

        ------------------------------------------------------------------
        -- ✅ ADDED: GLOBAL SORT INDEX
        ------------------------------------------------------------------
        INNER JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = s.ImportId
           AND gsi.PRAN = s.PRAN
           AND gsi.Category = N'SCHEME'

        WHERE s.ImportId = @ImportId
          AND s.ROW_NO = 3
          AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ORDER BY 
            s.PRAN,
            CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

        RETURN;
    END;

    ------------------------------------------------------------------
    -- ✅ ORIGINAL LOGIC (UNCHANGED)
    ------------------------------------------------------------------
    SELECT 
        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20))
        ) AS SId,

        CONCAT(
            CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)),
            CAST(s.PRAN AS nvarchar(20)),
            s.DATA_TIER
        ) AS SId_STR,

        s.PRAN AS Id,

        s.STATEMENT_TO_DATE AS INVDate,
        s.SCHEME_NAME AS Scheme,

        s.TOTAL_CONTRIBUTION AS TotalContribution,
        s.TOTAL_UNITS AS TotalUnits,
        s.LATEST_NAV AS NAV,

        s.NAV_DATE AS INVDate2,
        s.VALUE_AT_NAV AS HoldingValue,

        s.UNREALIZED_GAIN_LOSS AS Interest,

        CASE 
            WHEN s.DATA_TIER = 'T1' THEN 1
            ELSE 2
        END AS T,

        s.DATA_TIER AS T_STR,

        s.ALLOCATION,

        s.SCHEME_COUNT AS CT,

        s.ROW_NO AS ROW

    FROM dbo.vw_State_SchemeSummary_Normalized s

    INNER JOIN dbo.vw_State_T2SchemeUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN

    WHERE s.ImportId = @ImportId
      AND s.ROW_NO = 3
      AND (@Pran IS NULL OR s.PRAN = @Pran)
      AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ORDER BY 
        s.PRAN,
        CASE WHEN s.DATA_TIER = 'T1' THEN 1 ELSE 2 END;

END
GO
/****** Object:  StoredProcedure [dbo].[SP_TRANSACTION_QUERY]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[SP_TRANSACTION_QUERY]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ----------------------------------------------------
    -- 🔷 PAGINATION BLOCK
    ----------------------------------------------------
    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT *
        FROM (
            -------------------------------------------------
            -- 🔹 1. UNIT_OPEN_BAL (FIRST)
            -------------------------------------------------
            SELECT
                1 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                u.PRAN AS Id,
                u.FROM_DATE AS OBDate,
                'Opening Balance (Units till date)' AS OBHeading,
                u.SCHEME_NAME_1 AS Scheme,
                NULL AS Amount,
                NULL AS NAV,
                u.SCHEME_UNITS_1 AS Units,
                u.SCHEME_NAME_2 AS Scheme1,
                NULL AS Amount1,
                NULL AS NAV1,
                u.SCHEME_UNITS_2 AS Units1,
                u.SCHEME_NAME_3 AS Scheme2,
                NULL AS Amount2,
                NULL AS NAV2,
                u.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.UNIT_OPEN_BAL u
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = u.ImportId
               AND gsi.PRAN = u.PRAN
               AND gsi.TierNo = 1
               AND gsi.Category = N'SUBSCRIBER'
            WHERE u.ImportId = @ImportId
              AND u.TIER_TYPE = 'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -------------------------------------------------
            -- 🔹 2. TXN_DTLS_PART (MIDDLE)
            -------------------------------------------------
            SELECT
                2 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                t.PRAN AS Id,
                t.TRANS_DATE AS OBDate,
                t.PARTICULARS AS OBHeading,
                t.SCHEME_NAME_1 AS Scheme,
                t.SCHEME_AMOUNT_1 AS Amount,
                t.SCHEME_NAV_1 AS NAV,
                t.SCHEME_UNITS_1 AS Units,
                t.SCHEME_NAME_2 AS Scheme1,
                t.SCHEME_AMOUNT_2 AS Amount1,
                t.SCHEME_NAV_2 AS NAV1,
                t.SCHEME_UNITS_2 AS Units1,
                t.SCHEME_NAME_3 AS Scheme2,
                t.SCHEME_AMOUNT_3 AS Amount2,
                t.SCHEME_NAV_3 AS NAV2,
                t.SCHEME_UNITS_3 AS Units2,
                t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
            FROM dbo.TXN_DTLS_PART t
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = t.ImportId
               AND gsi.PRAN = TRY_CAST(t.PRAN AS bigint)
               AND gsi.TierNo = 1
               AND gsi.Category = N'SUBSCRIBER'
            WHERE t.ImportId = @ImportId
              AND t.TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -------------------------------------------------
            -- 🔹 3. TOTAL_TXN_DTLS_PART2 (LAST)
            -------------------------------------------------
            SELECT
                3 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                s.PRAN AS Id,
                s.STATEMENT_DATE AS OBDate,
                'Closing Balance' AS OBHeading,
                s.SCHEME_NAME_1 AS Scheme,
                s.SCHEME_AMOUNT_1 AS Amount,
                NULL AS NAV,
                s.SCHEME_UNITS_1 AS Units,
                s.SCHEME_NAME_2 AS Scheme1,
                s.SCHEME_AMOUNT_2 AS Amount1,
                NULL AS NAV1,
                s.SCHEME_UNITS_2 AS Units1,
                s.SCHEME_NAME_3 AS Scheme2,
                s.SCHEME_AMOUNT_3 AS Amount2,
                NULL AS NAV2,
                s.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.TOTAL_TXN_DTLS_PART2 s
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN = s.PRAN
               AND gsi.TierNo = 1
               AND gsi.Category = N'SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.TIER_TYPE = 'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

        ) X
        ORDER BY
            Id,
            SourceOrder,
            OBDate;

        RETURN;
    END;

    ----------------------------------------------------
    -- 🔷 NON-PAGINATION BLOCK
    ----------------------------------------------------
    SELECT *
    FROM (
        -------------------------------------------------
        -- 🔹 UNIT_OPEN_BAL
        -------------------------------------------------
        SELECT
            1 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            u.PRAN AS Id,
            u.FROM_DATE AS OBDate,
            u.NARRATION AS OBHeading,
            u.SCHEME_NAME_1 AS Scheme,
            NULL AS Amount,
            NULL AS NAV,
            u.SCHEME_UNITS_1 AS Units,
            u.SCHEME_NAME_2 AS Scheme1,
            NULL AS Amount1,
            NULL AS NAV1,
            u.SCHEME_UNITS_2 AS Units1,
            u.SCHEME_NAME_3 AS Scheme2,
            NULL AS Amount2,
            NULL AS NAV2,
            u.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId
          AND u.TIER_TYPE = 'T1'

        UNION ALL

        -------------------------------------------------
        -- 🔹 TXN_DTLS_PART
        -------------------------------------------------
        SELECT
            2 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            t.PRAN AS Id,
            t.TRANS_DATE AS OBDate,
            t.PARTICULARS AS OBHeading,
            t.SCHEME_NAME_1 AS Scheme,
            t.SCHEME_AMOUNT_1 AS Amount,
            t.SCHEME_NAV_1 AS NAV,
            t.SCHEME_UNITS_1 AS Units,
            t.SCHEME_NAME_2 AS Scheme1,
            t.SCHEME_AMOUNT_2 AS Amount1,
            t.SCHEME_NAV_2 AS NAV1,
            t.SCHEME_UNITS_2 AS Units1,
            t.SCHEME_NAME_3 AS Scheme2,
            t.SCHEME_AMOUNT_3 AS Amount2,
            t.SCHEME_NAV_3 AS NAV2,
            t.SCHEME_UNITS_3 AS Units2,
            t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId
          AND t.TIER_TYPE = N'T1'
          AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR t.PRAN <= @EndPran)

        UNION ALL

        -------------------------------------------------
        -- 🔹 TOTAL_TXN_DTLS_PART2
        -------------------------------------------------
        SELECT
            3 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            s.PRAN AS Id,
            s.STATEMENT_DATE AS OBDate,
            'Closing Balance' AS OBHeading,
            s.SCHEME_NAME_1 AS Scheme,
            s.SCHEME_AMOUNT_1 AS Amount,
            NULL AS NAV,
            s.SCHEME_UNITS_1 AS Units,
            s.SCHEME_NAME_2 AS Scheme1,
            s.SCHEME_AMOUNT_2 AS Amount1,
            NULL AS NAV1,
            s.SCHEME_UNITS_2 AS Units1,
            s.SCHEME_NAME_3 AS Scheme2,
            s.SCHEME_AMOUNT_3 AS Amount2,
            NULL AS NAV2,
            s.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId
          AND s.TIER_TYPE = 'T1'
          AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR s.PRAN <= @EndPran)

    ) X
    ORDER BY
        Id,
        SourceOrder,
        OBDate;

END;
GO
/****** Object:  StoredProcedure [dbo].[SP_TRANSACTION_QUERY_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   4. SP_TRANSACTION_QUERY_NON
   ============================================================ */
CREATE   PROCEDURE [dbo].[SP_TRANSACTION_QUERY_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT *
        FROM
        (
            -- 1. UNIT_OPEN_BAL (opening balance)
            SELECT
                1 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                u.PRAN_BI AS Id,
                u.FROM_DATE AS OBDate,
                'Opening Balance (Units till date)' AS OBHeading,
                u.SCHEME_NAME_1 AS Scheme,
                NULL AS Amount,
                NULL AS NAV,
                u.SCHEME_UNITS_1 AS Units,
                u.SCHEME_NAME_2 AS Scheme1,
                NULL AS Amount1,
                NULL AS NAV1,
                u.SCHEME_UNITS_2 AS Units1,
                u.SCHEME_NAME_3 AS Scheme2,
                NULL AS Amount2,
                NULL AS NAV2,
                u.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.UNIT_OPEN_BAL u
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = u.ImportId
               AND gsi.PRAN     = u.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE u.ImportId = @ImportId
              AND u.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -- 2. TXN_DTLS_PART (transactions)
            SELECT
                2 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                t.PRAN_BI AS Id,
                t.TRANS_DATE AS OBDate,
                t.PARTICULARS AS OBHeading,
                t.SCHEME_NAME_1 AS Scheme,
                t.SCHEME_AMOUNT_1 AS Amount,
                t.SCHEME_NAV_1 AS NAV,
                t.SCHEME_UNITS_1 AS Units,
                t.SCHEME_NAME_2 AS Scheme1,
                t.SCHEME_AMOUNT_2 AS Amount1,
                t.SCHEME_NAV_2 AS NAV1,
                t.SCHEME_UNITS_2 AS Units1,
                t.SCHEME_NAME_3 AS Scheme2,
                t.SCHEME_AMOUNT_3 AS Amount2,
                t.SCHEME_NAV_3 AS NAV2,
                t.SCHEME_UNITS_3 AS Units2,
                t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
            FROM dbo.TXN_DTLS_PART t
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = t.ImportId
               AND gsi.PRAN     = t.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE t.ImportId = @ImportId
              AND t.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -- 3. TOTAL_TXN_DTLS_PART2 (closing balance)
            SELECT
                3 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                s.PRAN_BI AS Id,
                s.STATEMENT_DATE AS OBDate,
                'Closing Balance' AS OBHeading,
                s.SCHEME_NAME_1 AS Scheme,
                NULL AS Amount,
                NULL AS NAV,
                s.SCHEME_UNITS_1 AS Units,
                s.SCHEME_NAME_2 AS Scheme1,
                NULL AS Amount1,
                NULL AS NAV1,
                s.SCHEME_UNITS_2 AS Units1,
                s.SCHEME_NAME_3 AS Scheme2,
                NULL AS Amount2,
                NULL AS NAV2,
                s.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.TOTAL_TXN_DTLS_PART2 s
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'NON_SUBSCRIBER'
            WHERE s.ImportId = @ImportId
              AND s.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ) X
        ORDER BY Id, SourceOrder, OBDate;

        RETURN;
    END;

    /* Non-window branch - kept verbatim from production. */
    SELECT *
    FROM
    (
        SELECT
            1 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            u.PRAN AS Id,
            u.FROM_DATE AS OBDate,
            u.NARRATION AS OBHeading,
            u.SCHEME_NAME_1 AS Scheme,
            NULL AS Amount,
            NULL AS NAV,
            u.SCHEME_UNITS_1 AS Units,
            u.SCHEME_NAME_2 AS Scheme1,
            NULL AS Amount1,
            NULL AS NAV1,
            u.SCHEME_UNITS_2 AS Units1,
            u.SCHEME_NAME_3 AS Scheme2,
            NULL AS Amount2,
            NULL AS NAV2,
            u.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId
          AND u.TIER_TYPE = 'T1'

        UNION ALL

        SELECT
            2 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            t.PRAN AS Id,
            t.TRANS_DATE AS OBDate,
            t.PARTICULARS AS OBHeading,
            t.SCHEME_NAME_1 AS Scheme,
            t.SCHEME_AMOUNT_1 AS Amount,
            t.SCHEME_NAV_1 AS NAV,
            t.SCHEME_UNITS_1 AS Units,
            t.SCHEME_NAME_2 AS Scheme1,
            t.SCHEME_AMOUNT_2 AS Amount1,
            t.SCHEME_NAV_2 AS NAV1,
            t.SCHEME_UNITS_2 AS Units1,
            t.SCHEME_NAME_3 AS Scheme2,
            t.SCHEME_AMOUNT_3 AS Amount2,
            t.SCHEME_NAV_3 AS NAV2,
            t.SCHEME_UNITS_3 AS Units2,
            t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId
          AND t.TIER_TYPE = N'T1'

        UNION ALL

        SELECT
            3 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            s.PRAN AS Id,
            s.STATEMENT_DATE AS OBDate,
            'Closing Balance' AS OBHeading,
            s.SCHEME_NAME_1 AS Scheme,
            NULL AS Amount,
            NULL AS NAV,
            s.SCHEME_UNITS_1 AS Units,
            s.SCHEME_NAME_2 AS Scheme1,
            NULL AS Amount1,
            NULL AS NAV1,
            s.SCHEME_UNITS_2 AS Units1,
            s.SCHEME_NAME_3 AS Scheme2,
            NULL AS Amount2,
            NULL AS NAV2,
            s.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId
          AND s.TIER_TYPE = 'T1'
    ) X
    WHERE (@Pran IS NULL OR X.Id = @Pran)
      AND (@StartPran IS NULL OR X.Id >= @StartPran)
      AND (@EndPran IS NULL OR X.Id <= @EndPran)
    ORDER BY Id, SourceOrder, OBDate;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_TRANSACTION_QUERY_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   4. SP_TRANSACTION_QUERY_NON
   ============================================================ */
CREATE   PROCEDURE [dbo].[SP_TRANSACTION_QUERY_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow IS NOT NULL AND @EndRow IS NOT NULL
    BEGIN
        SELECT *
        FROM
        (
            -- 1. UNIT_OPEN_BAL (opening balance)
            SELECT
                1 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                u.PRAN_BI AS Id,
                u.FROM_DATE AS OBDate,
                'Opening Balance (Units till date)' AS OBHeading,
                u.SCHEME_NAME_1 AS Scheme,
                NULL AS Amount,
                NULL AS NAV,
                u.SCHEME_UNITS_1 AS Units,
                u.SCHEME_NAME_2 AS Scheme1,
                NULL AS Amount1,
                NULL AS NAV1,
                u.SCHEME_UNITS_2 AS Units1,
                u.SCHEME_NAME_3 AS Scheme2,
                NULL AS Amount2,
                NULL AS NAV2,
                u.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.UNIT_OPEN_BAL u
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = u.ImportId
               AND gsi.PRAN     = u.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'SCHEME'
            WHERE u.ImportId = @ImportId
              AND u.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -- 2. TXN_DTLS_PART (transactions)
            SELECT
                2 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                t.PRAN_BI AS Id,
                t.TRANS_DATE AS OBDate,
                t.PARTICULARS AS OBHeading,
                t.SCHEME_NAME_1 AS Scheme,
                t.SCHEME_AMOUNT_1 AS Amount,
                t.SCHEME_NAV_1 AS NAV,
                t.SCHEME_UNITS_1 AS Units,
                t.SCHEME_NAME_2 AS Scheme1,
                t.SCHEME_AMOUNT_2 AS Amount1,
                t.SCHEME_NAV_2 AS NAV1,
                t.SCHEME_UNITS_2 AS Units1,
                t.SCHEME_NAME_3 AS Scheme2,
                t.SCHEME_AMOUNT_3 AS Amount2,
                t.SCHEME_NAV_3 AS NAV2,
                t.SCHEME_UNITS_3 AS Units2,
                t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
            FROM dbo.TXN_DTLS_PART t
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = t.ImportId
               AND gsi.PRAN     = t.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'SCHEME'
            WHERE t.ImportId = @ImportId
              AND t.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow

            UNION ALL

            -- 3. TOTAL_TXN_DTLS_PART2 (closing balance)
            SELECT
                3 AS SourceOrder,
                CAST(NULL AS VARCHAR(10)) AS S,
                s.PRAN_BI AS Id,
                s.STATEMENT_DATE AS OBDate,
                'Closing Balance' AS OBHeading,
                s.SCHEME_NAME_1 AS Scheme,
                NULL AS Amount,
                NULL AS NAV,
                s.SCHEME_UNITS_1 AS Units,
                s.SCHEME_NAME_2 AS Scheme1,
                NULL AS Amount1,
                NULL AS NAV1,
                s.SCHEME_UNITS_2 AS Units1,
                s.SCHEME_NAME_3 AS Scheme2,
                NULL AS Amount2,
                NULL AS NAV2,
                s.SCHEME_UNITS_3 AS Units2,
                NULL AS DeductionUnits
            FROM dbo.TOTAL_TXN_DTLS_PART2 s
            INNER JOIN dbo.State_GlobalSortIndex gsi
                ON gsi.ImportId = s.ImportId
               AND gsi.PRAN     = s.PRAN_BI
               AND gsi.TierNo   = 1
               AND gsi.Category = N'SCHEME'
            WHERE s.ImportId = @ImportId
              AND s.NORM_TIER_TYPE = N'T1'
              AND gsi.RowNo BETWEEN @StartRow AND @EndRow
        ) X
        ORDER BY Id, SourceOrder, OBDate;

        RETURN;
    END;

    /* Non-window branch - kept verbatim from production. */
    SELECT *
    FROM
    (
        SELECT
            1 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            u.PRAN AS Id,
            u.FROM_DATE AS OBDate,
            u.NARRATION AS OBHeading,
            u.SCHEME_NAME_1 AS Scheme,
            NULL AS Amount,
            NULL AS NAV,
            u.SCHEME_UNITS_1 AS Units,
            u.SCHEME_NAME_2 AS Scheme1,
            NULL AS Amount1,
            NULL AS NAV1,
            u.SCHEME_UNITS_2 AS Units1,
            u.SCHEME_NAME_3 AS Scheme2,
            NULL AS Amount2,
            NULL AS NAV2,
            u.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId
          AND u.TIER_TYPE = 'T1'

        UNION ALL

        SELECT
            2 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            t.PRAN AS Id,
            t.TRANS_DATE AS OBDate,
            t.PARTICULARS AS OBHeading,
            t.SCHEME_NAME_1 AS Scheme,
            t.SCHEME_AMOUNT_1 AS Amount,
            t.SCHEME_NAV_1 AS NAV,
            t.SCHEME_UNITS_1 AS Units,
            t.SCHEME_NAME_2 AS Scheme1,
            t.SCHEME_AMOUNT_2 AS Amount1,
            t.SCHEME_NAV_2 AS NAV1,
            t.SCHEME_UNITS_2 AS Units1,
            t.SCHEME_NAME_3 AS Scheme2,
            t.SCHEME_AMOUNT_3 AS Amount2,
            t.SCHEME_NAV_3 AS NAV2,
            t.SCHEME_UNITS_3 AS Units2,
            t.WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId
          AND t.TIER_TYPE = N'T1'

        UNION ALL

        SELECT
            3 AS SourceOrder,
            CAST(NULL AS VARCHAR(10)) AS S,
            s.PRAN AS Id,
            s.STATEMENT_DATE AS OBDate,
            'Closing Balance' AS OBHeading,
            s.SCHEME_NAME_1 AS Scheme,
            NULL AS Amount,
            NULL AS NAV,
            s.SCHEME_UNITS_1 AS Units,
            s.SCHEME_NAME_2 AS Scheme1,
            NULL AS Amount1,
            NULL AS NAV1,
            s.SCHEME_UNITS_2 AS Units1,
            s.SCHEME_NAME_3 AS Scheme2,
            NULL AS Amount2,
            NULL AS NAV2,
            s.SCHEME_UNITS_3 AS Units2,
            NULL AS DeductionUnits
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId
          AND s.TIER_TYPE = 'T1'
    ) X
    WHERE (@Pran IS NULL OR X.Id = @Pran)
      AND (@StartPran IS NULL OR X.Id >= @StartPran)
      AND (@EndPran IS NULL OR X.Id <= @EndPran)
    ORDER BY Id, SourceOrder, OBDate;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_TRANSACTION_QUERYT2]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===================== SUBSCRIBER ===================== */
CREATE PROCEDURE [dbo].[SP_TRANSACTION_QUERYT2]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH BaseData AS (
        SELECT
            1 AS SourceOrder,
            u.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(u.TIER_TYPE, '')))) AS DATA_TIER,
            u.FROM_DATE AS TRANS_DATE,
            'Opening Balance (Units till date)' AS PARTICULARS,
            u.SCHEME_NAME_1,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_1,
            CAST(NULL AS decimal(8, 4)) AS SCHEME_NAV_1,
            u.SCHEME_UNITS_1 AS SCHEME_UNITS_1,
            u.SCHEME_NAME_2,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_2,
            CAST(NULL AS decimal(8, 4)) AS SCHEME_NAV_2,
            u.SCHEME_UNITS_2 AS SCHEME_UNITS_2,
            u.SCHEME_NAME_3,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_3,
            CAST(NULL AS decimal(8, 4)) AS SCHEME_NAV_3,
            u.SCHEME_UNITS_3 AS SCHEME_UNITS_3,
            CAST(NULL AS decimal(22, 2)) AS WITHDRAWAL_DEDUCTION_UNITS,
            u.ImportId,
            u.Id
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId
          AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR u.PRAN <= @EndPran)

        UNION ALL

        SELECT
            2,
            t.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(t.TIER_TYPE, '')))),
            t.TRANS_DATE,
            t.PARTICULARS,
            t.SCHEME_NAME_1,
            t.SCHEME_AMOUNT_1,
            t.SCHEME_NAV_1,
            t.SCHEME_UNITS_1,
            t.SCHEME_NAME_2,
            t.SCHEME_AMOUNT_2,
            t.SCHEME_NAV_2,
            t.SCHEME_UNITS_2,
            t.SCHEME_NAME_3,
            t.SCHEME_AMOUNT_3,
            t.SCHEME_NAV_3,
            t.SCHEME_UNITS_3,
            t.WITHDRAWAL_DEDUCTION_UNITS,
            t.ImportId,
            t.Id
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId
          AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR t.PRAN <= @EndPran)

        UNION ALL

        SELECT
            3,
            s.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(s.TIER_TYPE, '')))),
            s.STATEMENT_DATE,
            'Closing Balance',
            s.SCHEME_NAME_1,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_1,
            CAST(NULL AS decimal(8, 4)),
            s.SCHEME_UNITS_1,
            s.SCHEME_NAME_2,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_2,
            CAST(NULL AS decimal(8, 4)),
            s.SCHEME_UNITS_2,
            s.SCHEME_NAME_3,
            CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_3,
            CAST(NULL AS decimal(8, 4)),
            s.SCHEME_UNITS_3,
            CAST(NULL AS decimal(22, 2)),
            s.ImportId,
            s.Id
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId
          AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran)
          AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ),
    EnrichedData AS (
        SELECT
            b.*,
            u.[Subscriber Correspondence PIN Code] AS PIN,
            gsi.RowNo
        FROM BaseData b
        INNER JOIN dbo.vw_State_T2SubscriberUniverse u
            ON u.ImportId = b.ImportId
           AND u.PRAN = b.PRAN
        LEFT JOIN dbo.State_GlobalSortIndex gsi
            ON gsi.ImportId = b.ImportId
           AND gsi.PRAN = b.PRAN
           AND gsi.Category = N'SUBSCRIBER'
    ),
    NumberedData AS (
        SELECT
            ROW_NUMBER() OVER (
                ORDER BY
                    PRAN,
                    TRANS_DATE,
                    CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END,
                    SourceOrder,
                    Id
            ) AS NId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20))) AS SId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20)), DATA_TIER) AS SId_STR,
            PRAN AS Id,
            PRAN AS PRAN,
            CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T,
            DATA_TIER AS T_STR,
            TRANS_DATE AS OBDate,
            PARTICULARS AS OBHeading,
            SCHEME_NAME_1 AS Scheme,
            SCHEME_AMOUNT_1 AS Amount,
            SCHEME_NAV_1 AS NAV,
            SCHEME_UNITS_1 AS Units,
            SCHEME_NAME_2 AS Scheme1,
            SCHEME_AMOUNT_2 AS Amount1,
            SCHEME_NAV_2 AS NAV1,
            SCHEME_UNITS_2 AS Units1,
            SCHEME_NAME_3 AS Scheme2,
            SCHEME_AMOUNT_3 AS Amount2,
            SCHEME_NAV_3 AS NAV2,
            SCHEME_UNITS_3 AS Units2,
            WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits,
            RowNo
        FROM EnrichedData
    )
    SELECT
        NId,
        SId,
        SId_STR,
        Id,
        PRAN,
        T,
        T_STR,
        OBDate,
        OBHeading,
        Scheme,
        Amount,
        NAV,
        Units,
        Scheme1,
        Amount1,
        NAV1,
        Units1,
        Scheme2,
        Amount2,
        NAV2,
        Units2,
        DeductionUnits
    FROM NumberedData
    WHERE
        (@StartRow IS NULL OR @EndRow IS NULL)
        OR (RowNo BETWEEN @StartRow AND @EndRow)
    ORDER BY
        Id,
        T,
        NId;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_TRANSACTION_QUERYT2_NON]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===================== NON-SUBSCRIBER ===================== */
CREATE PROCEDURE [dbo].[SP_TRANSACTION_QUERYT2_NON]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH BaseData AS (
        SELECT 1 AS SourceOrder, u.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(u.TIER_TYPE, '')))) AS DATA_TIER,
            u.FROM_DATE AS TRANS_DATE, 'Opening Balance (Units till date)' AS PARTICULARS,
            u.SCHEME_NAME_1, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_1, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_1, u.SCHEME_UNITS_1 AS SCHEME_UNITS_1,
            u.SCHEME_NAME_2, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_2, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_2, u.SCHEME_UNITS_2 AS SCHEME_UNITS_2,
            u.SCHEME_NAME_3, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_3, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_3, u.SCHEME_UNITS_3 AS SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)) AS WITHDRAWAL_DEDUCTION_UNITS, u.ImportId, u.Id
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran) AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
        UNION ALL
        SELECT 2, t.PRAN, UPPER(LTRIM(RTRIM(ISNULL(t.TIER_TYPE, '')))), t.TRANS_DATE, t.PARTICULARS,
            t.SCHEME_NAME_1, t.SCHEME_AMOUNT_1, t.SCHEME_NAV_1, t.SCHEME_UNITS_1,
            t.SCHEME_NAME_2, t.SCHEME_AMOUNT_2, t.SCHEME_NAV_2, t.SCHEME_UNITS_2,
            t.SCHEME_NAME_3, t.SCHEME_AMOUNT_3, t.SCHEME_NAV_3, t.SCHEME_UNITS_3,
            t.WITHDRAWAL_DEDUCTION_UNITS, t.ImportId, t.Id
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran) AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
        UNION ALL
        SELECT 3, s.PRAN, UPPER(LTRIM(RTRIM(ISNULL(s.TIER_TYPE, '')))), s.STATEMENT_DATE, 'Closing Balance',
            s.SCHEME_NAME_1, CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_1, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_1,
            s.SCHEME_NAME_2, CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_2, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_2,
            s.SCHEME_NAME_3, CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_3, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)), s.ImportId, s.Id
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran) AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ),
    EnrichedData AS (
        SELECT b.*, u.[Subscriber Correspondence PIN Code] AS PIN, gsi.RowNo
        FROM BaseData b
        INNER JOIN dbo.vw_State_T2NonSubscriberUniverse u ON u.ImportId = b.ImportId AND u.PRAN = b.PRAN
        LEFT JOIN dbo.State_GlobalSortIndex gsi ON gsi.ImportId = b.ImportId AND gsi.PRAN = b.PRAN AND gsi.Category = N'NON_SUBSCRIBER'
    ),
    NumberedData AS (
        SELECT ROW_NUMBER() OVER (ORDER BY PRAN, TRANS_DATE, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END, SourceOrder, Id) AS NId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20))) AS SId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20)), DATA_TIER) AS SId_STR,
            PRAN AS Id, PRAN AS PRAN, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T, DATA_TIER AS T_STR,
            TRANS_DATE AS OBDate, PARTICULARS AS OBHeading,
            SCHEME_NAME_1 AS Scheme, SCHEME_AMOUNT_1 AS Amount, SCHEME_NAV_1 AS NAV, SCHEME_UNITS_1 AS Units,
            SCHEME_NAME_2 AS Scheme1, SCHEME_AMOUNT_2 AS Amount1, SCHEME_NAV_2 AS NAV1, SCHEME_UNITS_2 AS Units1,
            SCHEME_NAME_3 AS Scheme2, SCHEME_AMOUNT_3 AS Amount2, SCHEME_NAV_3 AS NAV2, SCHEME_UNITS_3 AS Units2,
            WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits, RowNo
        FROM EnrichedData
    )
    SELECT NId, SId, SId_STR, Id, PRAN, T, T_STR, OBDate, OBHeading,
        Scheme, Amount, NAV, Units, Scheme1, Amount1, NAV1, Units1, Scheme2, Amount2, NAV2, Units2, DeductionUnits
    FROM NumberedData
    WHERE (@StartRow IS NULL OR @EndRow IS NULL) OR (RowNo BETWEEN @StartRow AND @EndRow)
    ORDER BY Id, T, NId;
END;
GO
/****** Object:  StoredProcedure [dbo].[SP_TRANSACTION_QUERYT2_SCHEME]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===================== SCHEME ===================== */
CREATE PROCEDURE [dbo].[SP_TRANSACTION_QUERYT2_SCHEME]
    @ImportId bigint,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL,
    @StartRow int = NULL,
    @EndRow int = NULL
AS
BEGIN
    SET NOCOUNT ON;

    ;WITH BaseData AS (
        SELECT 1 AS SourceOrder, u.PRAN,
            UPPER(LTRIM(RTRIM(ISNULL(u.TIER_TYPE, '')))) AS DATA_TIER,
            u.FROM_DATE AS TRANS_DATE, 'Opening Balance (Units till date)' AS PARTICULARS,
            u.SCHEME_NAME_1, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_1, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_1, u.SCHEME_UNITS_1 AS SCHEME_UNITS_1,
            u.SCHEME_NAME_2, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_2, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_2, u.SCHEME_UNITS_2 AS SCHEME_UNITS_2,
            u.SCHEME_NAME_3, CAST(NULL AS decimal(22,2)) AS SCHEME_AMOUNT_3, CAST(NULL AS decimal(8,4)) AS SCHEME_NAV_3, u.SCHEME_UNITS_3 AS SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)) AS WITHDRAWAL_DEDUCTION_UNITS, u.ImportId, u.Id
        FROM dbo.UNIT_OPEN_BAL u
        WHERE u.ImportId = @ImportId AND (@Pran IS NULL OR u.PRAN = @Pran)
          AND (@StartPran IS NULL OR u.PRAN >= @StartPran) AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
        UNION ALL
        SELECT 2, t.PRAN, UPPER(LTRIM(RTRIM(ISNULL(t.TIER_TYPE, '')))), t.TRANS_DATE, t.PARTICULARS,
            t.SCHEME_NAME_1, t.SCHEME_AMOUNT_1, t.SCHEME_NAV_1, t.SCHEME_UNITS_1,
            t.SCHEME_NAME_2, t.SCHEME_AMOUNT_2, t.SCHEME_NAV_2, t.SCHEME_UNITS_2,
            t.SCHEME_NAME_3, t.SCHEME_AMOUNT_3, t.SCHEME_NAV_3, t.SCHEME_UNITS_3,
            t.WITHDRAWAL_DEDUCTION_UNITS, t.ImportId, t.Id
        FROM dbo.TXN_DTLS_PART t
        WHERE t.ImportId = @ImportId AND (@Pran IS NULL OR t.PRAN = @Pran)
          AND (@StartPran IS NULL OR t.PRAN >= @StartPran) AND (@EndPran IS NULL OR t.PRAN <= @EndPran)
        UNION ALL
        SELECT 3, s.PRAN, UPPER(LTRIM(RTRIM(ISNULL(s.TIER_TYPE, '')))), s.STATEMENT_DATE, 'Closing Balance',
            s.SCHEME_NAME_1, CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_1, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_1,
            s.SCHEME_NAME_2,CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_2, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_2,
            s.SCHEME_NAME_3, CAST(NULL AS decimal(22, 2)) AS SCHEME_AMOUNT_3, CAST(NULL AS decimal(8,4)), s.SCHEME_UNITS_3,
            CAST(NULL AS decimal(22,2)), s.ImportId, s.Id
        FROM dbo.TOTAL_TXN_DTLS_PART2 s
        WHERE s.ImportId = @ImportId AND (@Pran IS NULL OR s.PRAN = @Pran)
          AND (@StartPran IS NULL OR s.PRAN >= @StartPran) AND (@EndPran IS NULL OR s.PRAN <= @EndPran)
    ),
    EnrichedData AS (
        SELECT b.*, u.[Subscriber Correspondence PIN Code] AS PIN, gsi.RowNo
        FROM BaseData b
        INNER JOIN dbo.vw_State_T2SchemeUniverse u ON u.ImportId = b.ImportId AND u.PRAN = b.PRAN
        LEFT JOIN dbo.State_GlobalSortIndex gsi ON gsi.ImportId = b.ImportId AND gsi.PRAN = b.PRAN AND gsi.Category = N'SCHEME'
    ),
    NumberedData AS (
        SELECT ROW_NUMBER() OVER (ORDER BY PRAN, TRANS_DATE, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END, SourceOrder, Id) AS NId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20))) AS SId,
            CONCAT(ISNULL(CAST(PIN AS nvarchar(10)), ''), CAST(PRAN AS nvarchar(20)), DATA_TIER) AS SId_STR,
            PRAN AS Id, PRAN AS PRAN, CASE WHEN DATA_TIER = 'T1' THEN 1 ELSE 2 END AS T, DATA_TIER AS T_STR,
            TRANS_DATE AS OBDate, PARTICULARS AS OBHeading,
            SCHEME_NAME_1 AS Scheme, SCHEME_AMOUNT_1 AS Amount, SCHEME_NAV_1 AS NAV, SCHEME_UNITS_1 AS Units,
            SCHEME_NAME_2 AS Scheme1, SCHEME_AMOUNT_2 AS Amount1, SCHEME_NAV_2 AS NAV1, SCHEME_UNITS_2 AS Units1,
            SCHEME_NAME_3 AS Scheme2, SCHEME_AMOUNT_3 AS Amount2, SCHEME_NAV_3 AS NAV2, SCHEME_UNITS_3 AS Units2,
            WITHDRAWAL_DEDUCTION_UNITS AS DeductionUnits, RowNo
        FROM EnrichedData
    )
    SELECT NId, SId, SId_STR, Id, PRAN, T, T_STR, OBDate, OBHeading,
        Scheme, Amount, NAV, Units, Scheme1, Amount1, NAV1, Units1, Scheme2, Amount2, NAV2, Units2, DeductionUnits
    FROM NumberedData
    WHERE (@StartRow IS NULL OR @EndRow IS NULL) OR (RowNo BETWEEN @StartRow AND @EndRow)
    ORDER BY Id, T, NId;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_BuildStateT1NonSubscriberSortIndex]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_BuildStateT1NonSubscriberSortIndex]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 1 AND Category = 'NON_SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        1,
        'NON_SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T1NonSubscriberUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_BuildStateT1SchemeSortIndex]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_BuildStateT1SchemeSortIndex]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 1 AND Category = 'SCHEME';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        1,
        'SCHEME',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T1SchemeUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_BuildStateT1SubscriberSortIndex]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_BuildStateT1SubscriberSortIndex]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 1 AND Category = 'SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        1,
        'SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T1SubscriberUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_BuildStateT2NonSubscriberSortIndex]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[usp_BuildStateT2NonSubscriberSortIndex]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 2 AND Category = 'NON_SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        2,
        'NON_SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T2NonSubscriberUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_BuildStateT2SchemeSortIndex]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[usp_BuildStateT2SchemeSortIndex]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 2 AND Category = 'SCHEME';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        2,
        'SCHEME',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T2SchemeUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_BuildStateT2SubscriberSortIndex]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_BuildStateT2SubscriberSortIndex]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;
    IF @ImportId <= 0
        THROW 50001, 'ImportId must be greater than zero.', 1;

    BEGIN TRAN;
    DELETE FROM dbo.State_GlobalSortIndex
    WHERE ImportId = @ImportId AND TierNo = 2 AND Category = 'SUBSCRIBER';

    INSERT INTO dbo.State_GlobalSortIndex
        (ImportId, TierNo, Category, RowNo, PRAN, RW, SID, CreatedAtUtc, RefreshedAtUtc)
    SELECT
        @ImportId,
        2,
        'SUBSCRIBER',
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        u.PRAN,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(20)), u.PRAN),
        NULL,
        SYSUTCDATETIME(),
        SYSUTCDATETIME()
    FROM dbo.vw_State_T2SubscriberUniverse u
    WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_ExcludePran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[usp_ExcludePran]
    @Pran bigint,
    @Reason nvarchar(500) = NULL
AS
BEGIN
    SET NOCOUNT ON;

    IF NOT EXISTS (SELECT 1 FROM dbo.ExcludedPRAN WHERE Id = @Pran)
    BEGIN
        INSERT INTO dbo.ExcludedPRAN (Id, Reason)
        VALUES (@Pran, @Reason);
    END
    ELSE
    BEGIN
        UPDATE dbo.ExcludedPRAN
        SET Reason = COALESCE(@Reason, Reason)
        WHERE Id = @Pran;
    END
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_FindStateT1NonSubscriberImportByPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE  PROCEDURE [dbo].[usp_FindStateT1NonSubscriberImportByPran]
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) u.ImportId
    FROM dbo.vw_State_T1NonSubscriberUniverse u
    WHERE u.PRAN = @Pran
    ORDER BY u.ImportId DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_FindStateT1SchemeImportByPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_FindStateT1SchemeImportByPran]
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) u.ImportId
    FROM dbo.vw_State_T1SchemeUniverse u
    WHERE u.PRAN = @Pran
    ORDER BY u.ImportId DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_FindStateT1SubscriberImportByPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_FindStateT1SubscriberImportByPran]
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) u.ImportId
    FROM dbo.vw_State_T1SubscriberUniverse u
    WHERE u.PRAN = @Pran
    ORDER BY u.ImportId DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_FindStateT2NonSubscriberImportByPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE  PROCEDURE [dbo].[usp_FindStateT2NonSubscriberImportByPran]
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) u.ImportId
    FROM dbo.vw_State_T2NonSubscriberUniverse u
    WHERE u.PRAN = @Pran
    ORDER BY u.ImportId DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_FindStateT2SchemeImportByPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE  PROCEDURE [dbo].[usp_FindStateT2SchemeImportByPran]
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) u.ImportId
    FROM dbo.vw_State_T2SchemeUniverse u
    WHERE u.PRAN = @Pran
    ORDER BY u.ImportId DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_FindStateT2SubscriberImportByPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

create   PROCEDURE [dbo].[usp_FindStateT2SubscriberImportByPran]
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) u.ImportId
    FROM dbo.vw_State_T2SubscriberUniverse u
    WHERE u.PRAN = @Pran
    ORDER BY u.ImportId DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetExcludedPrans]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[usp_GetExcludedPrans]
AS
BEGIN
    SET NOCOUNT ON;

    SELECT Id, Reason, ExcludedOn
    FROM dbo.ExcludedPRAN
    ORDER BY ExcludedOn DESC, Id DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateImportCounts]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE PROCEDURE [dbo].[usp_GetStateImportCounts]
    @ImportId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    /*
      Counts are computed independently per Universe.
      If a Universe can contain duplicates per PRAN, switch COUNT(*) to COUNT(DISTINCT PRAN)
      (or your key) to match business intent.
    */

    SELECT
        T1Subscriber     = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SubscriberUniverse     WHERE ImportId = @ImportId),
        T1NonSubscriber  = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1NonSubscriberUniverse  WHERE ImportId = @ImportId),
        T1Scheme         = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T1SchemeUniverse         WHERE ImportId = @ImportId),
        T2Subscriber     = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SubscriberUniverse     WHERE ImportId = @ImportId),
        T2NonSubscriber  = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2NonSubscriberUniverse  WHERE ImportId = @ImportId),
        T2Scheme         = (SELECT COUNT_BIG(1) FROM dbo.vw_State_T2SchemeUniverse         WHERE ImportId = @ImportId);
END
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateSelectorCounts]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE PROCEDURE [dbo].[usp_GetStateSelectorCounts]
(
    @TierNo INT,
    @Category VARCHAR(20),
    @MaxImports INT = 200
)
AS
BEGIN
    SET NOCOUNT ON;

    SET @Category = UPPER(LTRIM(RTRIM(@Category)));
    IF @MaxImports IS NULL OR @MaxImports <= 0
        SET @MaxImports = 200;

    DECLARE @UniverseView SYSNAME =
        CASE
            WHEN @TierNo = 1 AND @Category = 'SUBSCRIBER' THEN 'dbo.vw_State_T1SubscriberUniverse'
            WHEN @TierNo = 1 AND @Category = 'NON_SUBSCRIBER' THEN 'dbo.vw_State_T1NonSubscriberUniverse'
            WHEN @TierNo = 1 AND @Category = 'SCHEME' THEN 'dbo.vw_State_T1SchemeUniverse'
            WHEN @TierNo = 2 AND @Category = 'SUBSCRIBER' THEN 'dbo.vw_State_T2SubscriberUniverse'
            WHEN @TierNo = 2 AND @Category = 'NON_SUBSCRIBER' THEN 'dbo.vw_State_T2NonSubscriberUniverse'
            WHEN @TierNo = 2 AND @Category = 'SCHEME' THEN 'dbo.vw_State_T2SchemeUniverse'
            ELSE NULL
        END;

    IF @UniverseView IS NULL OR OBJECT_ID(@UniverseView, 'V') IS NULL
    BEGIN
        SELECT CAST(NULL AS BIGINT) AS ImportId, CAST(0 AS INT) AS TotalCount WHERE 1 = 0;
        RETURN;
    END;

    DECLARE @SchemaName SYSNAME = ISNULL(PARSENAME(@UniverseView, 2), 'dbo');
    DECLARE @ObjectName SYSNAME = PARSENAME(@UniverseView, 1);

    DECLARE @Sql NVARCHAR(MAX) = N'
;WITH TopImports AS
(
    SELECT TOP (@TopN) TRY_CAST(ih.ImportId AS BIGINT) AS ImportId
    FROM dbo.ImportHistory ih
    WHERE TRY_CAST(ih.ImportId AS BIGINT) IS NOT NULL
    ORDER BY TRY_CAST(ih.ImportId AS BIGINT) DESC
)
SELECT
    ti.ImportId,
    CAST(COUNT(DISTINCT TRY_CAST(u.PRAN AS BIGINT)) AS INT) AS TotalCount
FROM TopImports ti
LEFT JOIN ' + QUOTENAME(@SchemaName) + N'.' + QUOTENAME(@ObjectName) + N' u
    ON TRY_CAST(u.ImportId AS BIGINT) = ti.ImportId
   AND TRY_CAST(u.PRAN AS BIGINT) IS NOT NULL
GROUP BY ti.ImportId
ORDER BY ti.ImportId DESC;';

    EXEC sp_executesql @Sql, N'@TopN INT', @TopN = @MaxImports;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT1NonSubscriberBatch]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT1NonSubscriberBatch]
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'NON_SUBSCRIBER'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT1NonSubscriberCount]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT1NonSubscriberCount]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'NON_SUBSCRIBER';
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT1SchemeBatch]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT1SchemeBatch]
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SCHEME'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT1SchemeCount]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT1SchemeCount]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SCHEME';
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT1SubscriberBatch]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT1SubscriberBatch]
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SUBSCRIBER'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT1SubscriberCount]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT1SubscriberCount]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 1
      AND s.Category = 'SUBSCRIBER';
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT2NonSubscriberBatch]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT2NonSubscriberBatch]
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 2
      AND s.Category = 'NON_SUBSCRIBER'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT2NonSubscriberCount]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT2NonSubscriberCount]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 2
      AND s.Category = 'NON_SUBSCRIBER';
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT2SchemeBatch]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT2SchemeBatch]
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 2
      AND s.Category = 'SCHEME'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT2SchemeCount]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT2SchemeCount]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 2
      AND s.Category = 'SCHEME';
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT2SubscriberBatch]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT2SubscriberBatch]
    @ImportId bigint,
    @StartRow int,
    @BatchSize int
AS
BEGIN
    SET NOCOUNT ON;

    IF @StartRow < 1 SET @StartRow = 1;
    IF @BatchSize < 1 SET @BatchSize = 1;

    DECLARE @EndRow int = @StartRow + @BatchSize - 1;

    SELECT s.PRAN
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 2
      AND s.Category = 'SUBSCRIBER'
      AND s.RowNo BETWEEN @StartRow AND @EndRow
    ORDER BY s.RowNo;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_GetStateT2SubscriberCount]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_GetStateT2SubscriberCount]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT CAST(COUNT_BIG(1) AS INT) AS TotalRows
    FROM dbo.State_GlobalSortIndex s
    WHERE s.ImportId = @ImportId
      AND s.TierNo = 2
      AND s.Category = 'SUBSCRIBER';
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_HasStateT1NonSubscriberPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_HasStateT1NonSubscriberPran]
    @ImportId bigint,
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) 1
    FROM dbo.vw_State_T1NonSubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND u.PRAN = @Pran;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_HasStateT1SchemerPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_HasStateT1SchemerPran]
    @ImportId bigint,
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) 1
    FROM dbo.vw_State_T1SchemeUniverse u
    WHERE u.ImportId = @ImportId
      AND u.PRAN = @Pran;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_HasStateT1SubscriberPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_HasStateT1SubscriberPran]
    @ImportId bigint,
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) 1
    FROM dbo.vw_State_T1SubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND u.PRAN = @Pran;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_HasStateT2NonSubscriberPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_HasStateT2NonSubscriberPran]
    @ImportId bigint,
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) 1
    FROM dbo.vw_State_T2NonSubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND u.PRAN = @Pran;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_HasStateT2SchemePran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_HasStateT2SchemePran]
    @ImportId bigint,
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) 1
    FROM dbo.vw_State_T2SchemeUniverse u
    WHERE u.ImportId = @ImportId
      AND u.PRAN = @Pran;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_HasStateT2SubscriberPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_HasStateT2SubscriberPran]
    @ImportId bigint,
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT TOP (1) 1
    FROM dbo.vw_State_T2SubscriberUniverse u
    WHERE u.ImportId = @ImportId
      AND u.PRAN = @Pran;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_RefreshStateT1NonSubNomineeSnapshot]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   5. usp_RefreshStateT1NonSubNomineeSnapshot
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[usp_RefreshStateT1NonSubNomineeSnapshot]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @ImportId IS NULL OR @ImportId <= 0
        RETURN;

    DECLARE @existing bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_NomineeSnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_Nominee_Normalized
        WHERE ImportId = @ImportId
          AND DATA_TIER = N'T1'
    );

    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_NomineeSnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_NomineeSnapshot
        (
            ImportId,
            PRAN_BI,
            NOMINEE_ROW,
            DATA_TIER,
            NOMINEE_NAME,
            NOMINEE_PERCENTAGE
        )
        SELECT
            v.ImportId,
            v.PRAN,
            v.NOMINEE_ROW,
            CAST(v.DATA_TIER AS varchar(8)),
            CAST(v.NOMINEE_NAME AS varchar(175)),
            v.NOMINEE_PERCENTAGE
        FROM dbo.vw_State_Nominee_Normalized AS v
        WHERE v.ImportId = @ImportId
          AND v.DATA_TIER = N'T1';

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_RefreshStateT1NonSubSchemeSnapshot]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   4. usp_RefreshStateT1NonSubSchemeSnapshot
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[usp_RefreshStateT1NonSubSchemeSnapshot]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @ImportId IS NULL OR @ImportId <= 0
        RETURN;

    DECLARE @existing bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_SchemeSnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_SchemeSummary_Normalized
        WHERE ImportId = @ImportId
          AND DATA_TIER = N'T1'
    );

    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_SchemeSnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_SchemeSnapshot
        (
            ImportId,
            PRAN_BI,
            DATA_TIER,
            STATEMENT_TO_DATE,
            SCHEME_NAME,
            TOTAL_CONTRIBUTION,
            TOTAL_UNITS,
            LATEST_NAV,
            NAV_DATE,
            VALUE_AT_NAV,
            UNREALIZED_GAIN_LOSS,
            ALLOCATION,
            SCHEME_NO,
            SCHEME_COUNT,
            SCHEME_SOURCE,
            ROW_NO,
            rn
        )
        SELECT
            v.ImportId,
            v.PRAN,
            CAST(v.DATA_TIER AS varchar(8)),
            v.STATEMENT_TO_DATE,
            CAST(v.SCHEME_NAME AS varchar(120)),
            v.TOTAL_CONTRIBUTION,
            v.TOTAL_UNITS,
            v.LATEST_NAV,
            v.NAV_DATE,
            v.VALUE_AT_NAV,
            v.UNREALIZED_GAIN_LOSS,
            v.ALLOCATION,
            v.SCHEME_NO,
            v.SCHEME_COUNT,
            CAST(v.SCHEME_SOURCE AS varchar(7)),
            v.ROW_NO,
            v.rn
        FROM dbo.vw_State_SchemeSummary_Normalized AS v
        WHERE v.ImportId = @ImportId
          AND v.DATA_TIER = N'T1';

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_RefreshStateT1NonSubStatementFySnapshot]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ===========================================================================
   6. usp_RefreshStateT1NonSubStatementFySnapshot
   --------------------------------------------------------------------------- */
CREATE   PROCEDURE [dbo].[usp_RefreshStateT1NonSubStatementFySnapshot]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @ImportId IS NULL OR @ImportId <= 0
        RETURN;

    DECLARE @existing bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_StatementFySnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM
        (
            SELECT t.PRAN
            FROM dbo.vw_State_Transaction_Normalized AS t
            WHERE t.ImportId = @ImportId
              AND t.DATA_TIER = N'T1'
            GROUP BY t.PRAN
        ) g
    );

    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_StatementFySnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_StatementFySnapshot
        (
            ImportId,
            PRAN_BI,
            DATA_TIER,
            MIN_TXN_DATE,
            MAX_TXN_DATE
        )
        SELECT
            @ImportId        AS ImportId,
            t.PRAN           AS PRAN_BI,
            N'T1'            AS DATA_TIER,
            MIN(t.TXN_DATE)  AS MIN_TXN_DATE,
            MAX(t.TXN_DATE)  AS MAX_TXN_DATE
        FROM dbo.vw_State_Transaction_Normalized AS t
        WHERE t.ImportId = @ImportId
          AND t.DATA_TIER = N'T1'
        GROUP BY t.PRAN;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_RefreshStateT1NonSubUniverseSnapshot]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

/* ============================================================
   2. usp_RefreshStateT1NonSubUniverseSnapshot
   ============================================================ */
CREATE   PROCEDURE [dbo].[usp_RefreshStateT1NonSubUniverseSnapshot]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;
    SET XACT_ABORT ON;

    IF @ImportId IS NULL OR @ImportId <= 0
        RETURN;

    DECLARE @existing bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.State_T1NonSub_UniverseSnapshot
        WHERE ImportId = @ImportId
    );

    DECLARE @expected bigint =
    (
        SELECT COUNT_BIG(1)
        FROM dbo.vw_State_T1NonSubscriberUniverse
        WHERE ImportId = @ImportId
    );

    /* If already in sync, do nothing - cheap fast path that the C# helper
       additionally caches in-process, so this proc is a 2-COUNT call most
       of the time. */
    IF @existing = @expected AND @expected > 0
        RETURN;

    BEGIN TRAN;

        DELETE FROM dbo.State_T1NonSub_UniverseSnapshot
        WHERE ImportId = @ImportId;

        INSERT INTO dbo.State_T1NonSub_UniverseSnapshot
        (
            ImportId,
            PRAN_BI,
            SID,
            ImagePath,
            [PRAN Classification],
            [Tier-1 Status],
            [Tier-2 Status],
            [Tier-2 Tax Saver Status],
            [UPS Status],
            [Tier-1 Virtual Account status],
            [Tier-2 Virtual Account status],
            [Generation Date],
            [Investment Choice],
            [Subscriber First Name],
            [Subscriber Middle Name],
            [Subscriber Last Name],
            [Address],
            [Subscriber Correspondence PIN Code],
            [DDO Reg No],
            [DDO Office Name],
            [PAO Reg. No],
            [PAO Name],
            [IFA Status],
            [pao_gov_type],
            [pao_type],
            [Language Flag],
            [Subscriber Hindi First Name],
            [Subscriber Hindi Middle Name],
            [Subscriber Hindi Last Name],
            [Subscriber Mobile Number],
            [Subscriber e-mail ID],
            [DOB]
        )
        SELECT
            u.ImportId,
            u.PRAN_BI,
            CAST(u.SID AS varchar(64)),
            u.ImagePath,
            CAST(u.[PRAN Classification]            AS varchar(32)),
            CAST(u.[Tier-1 Status]                  AS varchar(64)),
            CAST(u.[Tier-2 Status]                  AS varchar(64)),
            CAST(u.[Tier-2 Tax Saver Status]        AS varchar(64)),
            CAST(u.[UPS Status]                     AS varchar(64)),
            CAST(u.[Tier-1 Virtual Account status]  AS varchar(64)),
            CAST(u.[Tier-2 Virtual Account status]  AS varchar(64)),
            u.[Generation Date],
            CAST(u.[Investment Choice] AS varchar(200)),
            CAST(u.[Subscriber First Name]  AS varchar(100)),
            CAST(u.[Subscriber Middle Name] AS varchar(100)),
            CAST(u.[Subscriber Last Name]   AS varchar(100)),
            CAST(u.[Address] AS varchar(max)),
            u.[Subscriber Correspondence PIN Code],
            CAST(u.[DDO Reg No]      AS varchar(20)),
            CAST(u.[DDO Office Name] AS varchar(200)),
            u.[PAO Reg. No],
            CAST(u.[PAO Name]       AS varchar(200)),
            CAST(u.[IFA Status]     AS varchar(10)),
            CAST(u.[pao_gov_type]   AS varchar(10)),
            CAST(u.[pao_type]       AS varchar(10)),
            CAST(u.[Language Flag]  AS varchar(10)),
            CAST(u.[Subscriber Hindi First Name]  AS varchar(200)),
            CAST(u.[Subscriber Hindi Middle Name] AS varchar(200)),
            CAST(u.[Subscriber Hindi Last Name]   AS varchar(200)),
            u.[Subscriber Mobile Number],
            CAST(u.[Subscriber e-mail ID] AS varchar(200)),
            u.[DOB]
        FROM dbo.vw_State_T1NonSubscriberUniverse u
        WHERE u.ImportId = @ImportId;

    COMMIT;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_RemoveExcludedPran]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO
CREATE   PROCEDURE [dbo].[usp_RemoveExcludedPran]
    @Pran bigint
AS
BEGIN
    SET NOCOUNT ON;

    DELETE FROM dbo.ExcludedPRAN
    WHERE Id = @Pran;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_AcctManagementQuery]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_AcctManagementQuery]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[CHANGE_DATE], 105) AS [Change Date],
        c.[CHANGE_TYPE_DES]
    FROM dbo.CHANGE_SUBSCRIBER_DTLS c
    INNER JOIN dbo.vw_State_ReportUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
       AND u.DATA_TIER = UPPER(LTRIM(RTRIM(c.[TIER_TYPE_FLAG])))
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[CHANGE_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_ContributionQuery]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_ContributionQuery]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        TRY_CAST(c.[PRAN] AS bigint) AS PRAN,
        UPPER(LTRIM(RTRIM(c.[TIER_TYPE]))) AS DATA_TIER,
        TRY_CONVERT(date, c.[TRANS_DATE], 105) AS [Date],
        c.[Particulars],
        TRY_CAST(c.[EMPLOYEE_CONTRIBUTION] AS decimal(22, 2)) AS [Employee Contribution (in Rs.)],
        TRY_CAST(c.[EMPLOYER_CONTRIBUTION] AS decimal(22, 2)) AS [Employer's Contribution (in Rs.)],
        TRY_CAST(c.[TOTAL_AMOUNT] AS decimal(22, 2)) AS [Total (in Rs.)],
        c.[UPLOADED_PROCESSED_BY]
    FROM dbo.INV_REDEM_DTLS c
    INNER JOIN dbo.vw_State_ReportUniverse u
        ON u.ImportId = c.ImportId
       AND u.PRAN = TRY_CAST(c.[PRAN] AS bigint)
       AND u.DATA_TIER = UPPER(LTRIM(RTRIM(c.[TIER_TYPE])))
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR TRY_CAST(c.[PRAN] AS bigint) = @Pran)
    ORDER BY TRY_CAST(c.[PRAN] AS bigint), TRY_CONVERT(date, c.[TRANS_DATE], 105);
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_NomineeQuery]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_NomineeQuery]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        n.NOMINEE_ROW,
        n.PRAN,
        n.DATA_TIER,
        n.NOMINEE_NAME,
        n.NOMINEE_PERCENTAGE
    FROM dbo.vw_State_Nominee_Normalized n
    INNER JOIN dbo.vw_State_ReportUniverse u
        ON u.ImportId = n.ImportId
       AND u.PRAN = n.PRAN
       AND u.DATA_TIER = n.DATA_TIER
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR n.PRAN = @Pran)
    ORDER BY n.PRAN, n.NOMINEE_ROW;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_ReportCounts]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_ReportCounts]
    @ImportId bigint
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        REPORT_TIER,
        IS_SUBSCRIBER,
        COUNT(*) AS TotalPrans
    FROM dbo.vw_State_ReportUniverse
    WHERE ImportId = @ImportId
    GROUP BY REPORT_TIER, IS_SUBSCRIBER
    ORDER BY REPORT_TIER, IS_SUBSCRIBER DESC;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_ReportQuery]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_ReportQuery]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL,
    @StartPran bigint = NULL,
    @EndPran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        CONCAT(CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), CAST(u.PRAN AS nvarchar(20)),
               CASE WHEN UPPER(@ReportTier) = 'T2' THEN u.DATA_TIER ELSE '' END) AS SId,
        CONCAT(
            ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN, u.DATA_TIER),
            ' / ',
            ISNULL(u.[DDO Reg No], ''),
            ' / ',
            ISNULL(CAST(u.[PAO Reg. No] AS nvarchar(20)), '')
        ) AS Rw,
        ROW_NUMBER() OVER (ORDER BY CAST(u.[Subscriber Correspondence PIN Code] AS nvarchar(10)), u.PRAN, u.DATA_TIER) AS [Row],
        u.ImportId,
        u.PRAN,
        u.REPORT_TIER,
        u.DATA_TIER,
        u.[Tier-1 Status] AS [Tier-1 Status],
        u.[Tier-2 Status] AS [Tier-2 Status],
        u.[Tier-2 Tax Saver Status] AS [Tier-2 Tax Saver Status],
        u.[UPS Status] AS [UPS Status],
        u.[Tier-1 Virtual Account status] AS [Tier-1 Virtual Account status],
        u.[Tier-2 Virtual Account status] AS [Tier-2 Virtual Account status],
        u.[Generation Date] AS [Generation Date],
        u.[Investment Choice] AS [Investment Choice],
        u.[Subscriber First Name] AS [Subscriber First Name],
        u.[Subscriber Middle Name] AS [Subscriber Middle Name],
        u.[Subscriber Last Name] AS [Subscriber Last Name],
        u.[Subscriber Correspondence Address Line 1] AS [Subscriber Correspondence Address Line 1],
        u.[Subscriber Correspondence Address Line 2] AS [Subscriber Correspondence Address Line 2],
        u.[Subscriber Correspondence Address Line 3] AS [Subscriber Correspondence Address Line 3],
        u.[Road/Street No.] AS [Road/Street No.],
        u.[Landmark] AS [Landmark],
        u.[Subscriber Correspondence Address Line 4] AS [Subscriber Correspondence Address Line 4],
        u.[Subscriber Correspondence PIN Code] AS [Subscriber Correspondence PIN Code],
        u.[Subscriber Correspondence State Code] AS [Subscriber Correspondence State Code],
        u.[Subscriber Correspondence Country Code] AS [Subscriber Correspondence Country Code],
        u.[DDO Reg No] AS [DDO Reg No],
        u.[DDO Office Name] AS [DDO Office Name],
        u.[PAO Reg. No] AS [PAO Reg. No],
        u.[PAO Name] AS [PAO Name],
        u.[IFA Status] AS [IFA Status],
        u.[pao_gov_type] AS [pao_gov_type],
        u.[pao_type] AS [pao_type],
        u.[Language Flag] AS [Language Flag],
        u.[Subscriber Hindi First Name] AS [Subscriber Hindi First Name],
        u.[Subscriber Hindi Middle Name] AS [Subscriber Hindi Middle Name],
        u.[Subscriber Hindi Last Name] AS [Subscriber Hindi Last Name],
        u.[Subscriber Mobile Number] AS [Subscriber Mobile Number],
        u.[Subscriber e-mail ID] AS [Subscriber e-mail ID],
        u.[DOB] AS [DOB]
    FROM dbo.vw_State_ReportUniverse u
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR u.PRAN = @Pran)
      AND (@StartPran IS NULL OR u.PRAN >= @StartPran)
      AND (@EndPran IS NULL OR u.PRAN <= @EndPran)
    ORDER BY SID;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_SchemeSummaryQuery]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_SchemeSummaryQuery]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        s.PRAN,
        s.DATA_TIER,
        s.STATEMENT_TO_DATE,
        s.SCHEME_NAME,
        s.TOTAL_CONTRIBUTION,
        s.TOTAL_UNITS,
        s.LATEST_NAV,
        s.NAV_DATE,
        s.VALUE_AT_NAV,
        s.UNREALIZED_GAIN_LOSS,
        s.ALLOCATION,
        s.SCHEME_NO,
        s.SCHEME_COUNT,
        s.SCHEME_SOURCE,
        s.ROW_NO
    FROM dbo.vw_State_SchemeSummary_Normalized s
    INNER JOIN dbo.vw_State_ReportUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN
       AND u.DATA_TIER = s.DATA_TIER
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR s.PRAN = @Pran)
    ORDER BY s.PRAN, s.ROW_NO;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_StatementDate]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_StatementDate]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        MIN(t.TXN_DATE) AS FYStart,
        MAX(t.TXN_DATE) AS FYEnd,
        DATEADD(YEAR, 1, MIN(t.TXN_DATE)) AS SDate,
        GETDATE() AS GDate
    FROM dbo.vw_State_Transaction_Normalized t
    INNER JOIN dbo.vw_State_ReportUniverse u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN
       AND u.DATA_TIER = t.DATA_TIER
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR t.PRAN = @Pran);
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_SummaryQuery]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_SummaryQuery]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    WITH SummaryRows AS
    (
        SELECT
            b.ImportId,
            TRY_CAST(b.[PRAN] AS bigint) AS PRAN,
            UPPER(LTRIM(RTRIM(b.[TIER_TYPE]))) AS DATA_TIER,
            TRY_CONVERT(date, b.[STATEMENT_TO_DATE]) AS [Statement To Date],
            TRY_CAST(b.[TOTAL_CONTRIBUTION] AS decimal(22, 2)) AS [Total Contribution (Rs.)],
            TRY_CAST(b.[CURRENT_VALUATION] AS decimal(22, 2)) AS [Current Valuation (Rs.)],
            TRY_CAST(b.[GAIN_LOSS] AS decimal(22, 2)) AS [Gain/Loss (Rs.)],
            TRY_CONVERT(decimal(18, 6), REPLACE(t.[RETURN_ON_INVESTMENT_XIRR], ',', '')) AS [Return on investment (XIRR)]
        FROM dbo.INVESTMENT_DETAILS_BLOCK1 b
        LEFT JOIN dbo.TOTAL_INV_DTLS_BLOCK2 t
            ON t.ImportId = b.ImportId
           AND TRY_CAST(t.[PRAN] AS bigint) = TRY_CAST(b.[PRAN] AS bigint)
           AND UPPER(LTRIM(RTRIM(t.[TIER_TYPE]))) = UPPER(LTRIM(RTRIM(b.[TIER_TYPE])))
        WHERE TRY_CAST(b.[PRAN] AS bigint) IS NOT NULL
    )
    SELECT
        s.PRAN,
        s.DATA_TIER,
        s.[Statement To Date],
        s.[Total Contribution (Rs.)],
        s.[Current Valuation (Rs.)],
        s.[Gain/Loss (Rs.)],
        s.[Return on investment (XIRR)]
    FROM SummaryRows s
    INNER JOIN dbo.vw_State_ReportUniverse u
        ON u.ImportId = s.ImportId
       AND u.PRAN = s.PRAN
       AND u.DATA_TIER = s.DATA_TIER
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR s.PRAN = @Pran)
    ORDER BY s.PRAN;
END;
GO
/****** Object:  StoredProcedure [dbo].[usp_State_TransactionQuery]    Script Date: 20-05-2026 13:05:14 ******/
SET ANSI_NULLS ON
GO
SET QUOTED_IDENTIFIER ON
GO

CREATE   PROCEDURE [dbo].[usp_State_TransactionQuery]
    @ImportId bigint,
    @ReportTier varchar(2),
    @IsSubscriber bit,
    @Pran bigint = NULL
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        t.PRAN,
        t.DATA_TIER,
        t.TXN_STAGE,
        t.TXN_DATE,
        t.TXN_PARTICULARS,
        t.SCHEME_NAME,
        t.TXN_AMOUNT,
        t.TXN_NAV,
        t.TXN_UNITS,
        t.WITHDRAWAL_DEDUCTION_UNITS,
        t.CLOSING_BALANCE,
        t.TXN_SOURCE
    FROM dbo.vw_State_Transaction_Normalized t
    INNER JOIN dbo.vw_State_ReportUniverse u
        ON u.ImportId = t.ImportId
       AND u.PRAN = t.PRAN
       AND u.DATA_TIER = t.DATA_TIER
    WHERE u.ImportId = @ImportId
      AND u.REPORT_TIER = UPPER(@ReportTier)
      AND u.IS_SUBSCRIBER = @IsSubscriber
      AND (@Pran IS NULL OR t.PRAN = @Pran)
    ORDER BY t.PRAN, t.TXN_DATE, t.TXN_STAGE, t.SCHEME_NAME;
END;
GO
USE [master]
GO
ALTER DATABASE [NSDLProteanSG] SET  READ_WRITE 
GO
