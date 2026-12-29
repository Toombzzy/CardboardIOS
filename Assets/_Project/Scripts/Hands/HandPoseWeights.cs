namespace CardboardXR.Hands
{
    // Made by Tools/train_hand_pose.py from HaGRIDv2 (https://github.com/hukenovs/hagrid) and made-up hands. Unlike the rest of the app, these numbers
    // are under that dataset's licence, a variant of CC BY-SA 4.0: see THIRD_PARTY_NOTICES.md.
    public static class HandPoseWeights
    {
        // Each layer's weights, input by input, and then its biases, as 16-bit floats.
        public const string k_Layers =
            "AIAAAACAAAAAAACAAAAAAAAAAIAAAAAAAIAAgAAAAAAAAACAAIAAgACAAIAAgACAAIAAAAAAAIAAgAAAAIAAgAAAAIAAAACAAAAAAACAAAAAAACAAIAAgACA" +
            "AAAAgAAAAAAAAACAAAAAAACAAIAAAACAAIAAAACAAAAAgACAAIAAAAAAAIAAgAAAAIAAgAAAAAAAAACAAIAAgACAAAAAgAAAAIAAAACAAIAAgAAAAAAAAAAA" +
            "AIAAgACAAIAAAACAAAAAgAAAAAAAAACAAAAAAAAAAAAAAACAAIAAAAAAAAAAAACAAIAAAACAAIAAAAAAAIAAgAAAAIAAAACAAIAAgFUxQDlfM2ujNLmCuqa5" +
            "DjIMOD45QTWBMji4DiG1L72xF7r4ubM7YDnMumg0DCSpK4w5+LSkNfqx+y2EOHi0q5a0tdiym7U3qyE4azwCOG+v7zhONCSoOzXqsM6sBzYdusWvNrg1rCs1" +
            "8zm4sQeyphU5OrS6STbEtD2snDgNOXExW7QmOC80RbZaMDk1CzeBMhEvza5EsGoxlLi5Ltezq5tuNLO5aDilt/w5NbmsMpI1cDHSsjm0WLQgNUA0HbVWMzu0" +
            "xS6fNUowfzPSrfe11LnpOCC0ljZzMLm1Xrd8uDayVK6PNHWvYro6MGM1UjYFtkM3+rBMt5k3Ai8GtrktarNIog40yrByro+tNDApMDI5yzQ8Lv+0MS0kMjwp" +
            "56n0tVG9SrcKutO10xT1tjiv8axhuLgrEaLqsWqpFjMIOHisKbTmNLevqbUOMmY6uq9orNS5k7hFPI04IaYDJVuoHCfUr2E24Td5pEY49zTCpJ+2iraSLLGr" +
            "SCaoLYctIbg7KCmxlyxhOBexsyjlMJE5LSfXskS5BSVsMQW0ZytYM3M3mjQptsAwRKt5MM21fyAcrWG3M6LpsDCsnScFN/Cs3S78LX0uZq0CNUqo1DXiNb21" +
            "Vzd8suy1lTTksCerCzakMyIwDTbqKzcuwTNlNWItvbJ/NRYxTamRrMSyX7f3LA8wpbH+K/SfELKBNtSzizbhuAW3XrvdvN0vJS9CMLs2Ozh6IMk06LXGNksx" +
            "x7ZCMk23eTddOv+zbD0WL1e4Izh1OtA1SbwPtHQuny61uq62gTc2MNm4uLZjs1W3vDJTIrMwhTyfKLO3HrQwrLe2trRQIJuxQ7NOs0GvVjgTrmCkPrQgtw8x" +
            "1zWhN1w1wrHAJWk0OTc3NR08IrReNmY0QzJJPDmt2qypJIo0hrOormYhhDIqpzksB7Y4Omys/qwKNVsr7zGtuoW0SqxxtHGwwji/LO8znanCqbYwqy9ntjcp" +
            "AjYUrRo0vTcFMz40e71IuIQtOi6mLMszvbZqt2I4LC+4LkGnkLV2LNw3azhltEux8LRkvLw1FDnwryY0jbImtOw4ObJQsXc7/y6COakyI7BAslGoGzx8sKqs" +
            "tLyaN7q5AzV/qgSzJSjPtHy50bINvWy0hygaOMg1EbnstAMxf6oYPSe8NqtFOCwxdLmTNE47cbqGs5g6yDdmN8aoLLIMNT0wOS8vLWQ3ySy5Kk+wbTAoNTCp" +
            "mjmpuoW3bTwnssezSqr4reU0IrYvrye54DRVtuq6MTdDIVo4GLL2OCuxCLRmuC+yS7K0qdMyabTvpW8tQjW2spWuurW9uTQxHrrgsLwwC6m2tMGzJDiRtzQ5" +
            "wzkKJAWwyTCdI7EtlbaDMvq3FTZcr3wpIrjwLIG1yLYvt1o5dLUKsI0ptLCjMIYp6DBEqqw3v7OZNaI0N6crsV6sYTqDsrQ4JCpAo4M4OSs6NR2zoS+FNwu4" +
            "OyuJNm04C6/BNKCxtbakqIO6aTrjrJswaLmuLnCyVByrrfY2oawlMrssuDOluQS6KaikrEsz/rnNtCA40jXLtKm10y8JKzSzX7ldtHO3qzJ6NkY2uieqNu2w" +
            "jjMKNr61hDIbNYMyR7WXKEqrbDG0K5IsoSrVqnUw8rEvrwWtVC3lMTc3DDAKsTu1K6BONPM2VLaGscOsSTcFLqQuai7zN4iyAjfzsgstOTIpM5+zK68SH7Q1" +
            "cTK+KhIzhjjVLMuxjTRYs0m2WaGfOW8mCbQqNKszLrTaKqM0LDWCOREXMDWQNOK1mbIOqgW4Ebbit+M1TrYHObWt7zbjrw2gaKv8sGouvip7MTwy1CyluGcq" +
            "srHhM0Uz8a8KMO22vzM6MRa1VbfysYOhCirQMC84KLcdNdyogTX7MoI6wK5bNvUsbrjFNC4wYjYxta4rZrHoMp8vnzaYrlime7HislSzHCxTsbwrADexM9K0" +
            "A7AztUy2Rxyop+OwwrijML8uTykILQayvLXvpiOw7DYNMR2uVjHgJ3CsATIVN5i1DjPmJYoyE7RUMiyt/yP1LNIzwrATrzktGqIlpZQtDi7CNzMxbbA/NDeu" +
            "7raasUAwYzO5NIwqEy50L4u0/CewK3Mkozf2Mc0sg7JXs8AyGLMwtom1QbyOMsW0LLBRroo06LOytS+0gTQtLJoxDrdrOJqvcqIUL64lhjSSMMSxrKzWryUu" +
            "VS9qtfKybbi/qZKqGS0uOAKyqjZ7r4s2yZmUOHexU7YltkC1KTJep16zGagEsFqx9Depp68xD7uxM7EzL7Zqs4eufrMkNdMxLTSpLksxabK1NPodzLChrGOr" +
            "6jCBLNUrv6nLL+YyjDSBtdCwvzQbt7EgfKwVsPylCzcQuca1EizysdoyW7RMuIcZdTAAN1q0MK0XLHG0+rUMrZk2cy4gNQurUDy2t7W1eDYiLsGzkzDQOQas" +
            "/zhVKD2y1DBItfW12Stuscy19yojLqw3rzngL626XyKCrri6YjLHNIWvFraNrO41mTSzNFK81jpgsm0wI7R/sNYt8bh1rtO0hjW+MMSr1SfRqMg1PiskN+Gs" +
            "bqlVOPk6BrgiNH24bbZZqZe4uw97MAWtyqccMB04+7EHtoUuOKbxtT21lzgiM7O11y1MOFOltDa3uVovjjYgN344YTNmNMMk+7FooO4oCrXzHKgnLDJ3sBwl" +
            "cC+utzitz7iCr5qtkzCJrg47+TaeMY+vN7S4OGK4i7a/LWu58S8CMUi0DRZiNfUwobTGoBquCAAKAAiABoAEgAAABYABAAUACYApgBEADgADAAYABIADAAUA" +
            "CQAEgAsAA4ATgAaABoANgAOAC4ALAAyAHYAGgAEAFAAJAAcABIADAAaADAACgA4AAwAIAAYABwAPgAcAC4AFgAyAA4AHAAoAAAAIAAGAGIAIAAIABAABAAkA" +
            "DwAhNbA1CzXMtdq3n7aKKQq1ATBvtM0rBzEOM88qpaqLtBcrVKTvG78o6TXENSS5ZzZ/rS8wLjg6sJOs/CTtKc44sySjtP6sGbRqtf+tv7NlMzEz9ypMMVWs" +
            "c68UtrI3KrLfKw05aTWLM6km1Kx/tACxnp0kNPmpTTh7NCKuTLA8NGE19Ce8LQuwsy8MOZGyKLS7OGmyZSxjMLmmVjAOmTWpcS5BJtkv8S04mzknWLDvs9W0" +
            "izAmpbyptTBYOe+zy7QetkYpljV4MOK0UDY9JieoWLT/LG2w7S6QNY4xIzHfs6U3fi5ytMyoc6+IrRG0169MtlkpdrdsNpO07zP7Ndaxz6TmLuevYjRis1Yt" +
            "BzTvM7Q3dLK1LsCdFS0qMAIl7iqVsQgreK4jsA84qTSCrC4ubSgxLIQ1CKBIJgCuYLPbpto2f7TNMvK0Va5pNTAwpC76M7Ci9p4Mqqevv6ybtY6poi0YM/4o" +
            "BTB3MrOyqjlJsPmxX7FwqFepgymDsd00MxiHtnUxTq/PtLigVzP7srW2+qAfL0cktbOYqjEtg7AitGGCLTXWJAW2zKynLwGuWLEnNJauEiqQI6Kw5LDQtJqv" +
            "YbfOrYMtNbI0rD4dry+WrtA3QjYVs3k3NDaBDFQrWLJ/Lg6yJCgPMJy0MCP6tiIlO7TfJ6e5qCjcsjU1NTW1MTaofihNpzcyAjFhNbIxVC3cMTCtlSTLtPKl" +
            "q7d0tu+mfLOsIBK0TjDFMUu2CTU+sQY20TdrsAGvhx2IKAQysjAJLC0phzRBJMY2pa8cMhm4fzXwMbYxYrXpMwIv+Ld1qNwsdrfTJvAu8TWfJJ4xy7CrsB+t" +
            "fyfsMpytAaoNLrwzIrQ4L6uxzymMtEO3DjFvLPC0xDLTroKr/zBdEbCr/S8ksbYpCbEmuVOwiDH6rOMy7zQws2CrFjAKNOGxLS9Dr282lSLUNEoyVzDBKp8k" +
            "D7D4Kz8eYjNENHgtBCk8skAurqVZLBU2FC3HNHin1TIXNnwxHDKFLEqpoS4ytZCc9SxMMrOvw6zos0mnuTUtMBGvqK+oKIAt7rAlrP+6DjWEMCs187KWNDm0" +
            "g7V4tHImxawZKjm5nLe9qqKg/TRhM/U1/6zWLzoxdy+BNOArvrYvtpgwErFYMe0zczSGLjc3f7N0Ku+1nrVLLWUwPKzBtSk0J7QosNek6jaxNBc2e6wrsMO1" +
            "zSToKvUsjjVqOS4x/zCbNFapObKkoowtLrCdsSuwI7SMt7OzMDKrMyK4YqvaMqq0eTVLrx81RK26sIq3SDNqNRIv2Km2NJ25YbI1qE2v3bYoN3Aiqbm5tf4w" +
            "FSVZp08s7im8MX00Mi8wq1quDrIRrt+wNjJQKw24Abh8vFAyZZ98Mp4mkzFis9+0MDestCg0mSiqMbUwXCI8Lmu1YatdLTOz4zG/Kvg2UDQOtrEzcK33H4Yy" +
            "CrPMLyg0crErJX+s4af+snsz2ycisOqtqjRHNECwh7FyKMe1dSVPOjGsNDWnNuKxMTAstZw0RrV8rCS2wiwHsEk0PbCULvy3Hh9oriKybyXCsVo4FzkbJLIy" +
            "HzGxrYisXZmvIiMw2LS1sRcsSy7bMlur1zJoKnMsrrXHt58zbasLrZQz+jd0tzUwSrFgskEv8zB6LCc2gCVErSOzcTPXMdkzSrE9sBAvHqhzM5ww7zGsMj+s" +
            "by3at7QwSLlWL9g2gy08NBWtcjjysU2kY6UAGTOw5rSFMsq2szjqM8y0ErRBK4euFLEsG6Eq6DC0K4guDq0LMjEw9TKVsHQ0BjCVNP004rGzMuKdCK2gLakm" +
            "QKbtL6M0wCEBL8QzBTDXLEmyHqjftKWwYbRCLf+zEqwBqx+tGKo9sjk1o7BNsRQtAiSVJta2vLR7KGepm610KH4vbLC8NmYtdLA6uFgwOC9EKEi2s41SMdkg" +
            "PLSDpT0vebRXMXEp6TJfNn6vxDaSLqOkAS0pKg4s8riMMHO2MiwstkGvkDB6OZwvGShgM7k1USlSLmAoda5IMXOu+qmyKlW0wjRiKmcrErRFM5mywanAszyy" +
            "sLL8LuA2HjLnKiEtF62oNKOy+CTnsWI0K7VFrlUqaDUSrSyuHLZ6tL81kjYsrTa0/DfgIjI4r6zptTevAzCXpGMvbjiCth8xJisUNIqxOChhrYSs6C09NCIs" +
            "wKwZsvY3+DC0K2y4WbRPo+G4UiggqvstjadcsKOzTjg9MWyyQbUnOYc1lq/PLU4ouKfUsnerfbfptxGxSzB9r+uwZbDurvOoPSTEqGwu7rDFLE6krbWvsrkt" +
            "gK9uNIs1Qq5jpM6x0jN1uBSmfTNJNLcyB6+crjg1RzTpJVCtPDAFpGul6a3FLW+sdrK4LXq1PrKkN/gsQTHsrMEnMyTSNbI0ojRori60P7JfsMM2VDWPNJus" +
            "srFNtKe1byR6rLStsSnbsfGpWDECtko5DC2AqrYUpzJir4G0TLjHsqAvErYAn5e5prQEssmUUbRxshovKzGstxY3gbXiLHay/Dg2Jg02Ky6xNjCw6a+QOJkz" +
            "KDHcrU2tn7X+sLUnHqZCNVY1QToaLcGscKXuMOSk9zIsrO2wyzCSOSipqbVjN1A3F7dkqMwTZjalLq2lHa7nNKg2H7eTsvu3fDWmuSI1Ryn0t3ExdzRGuEGt" +
            "r6yrLJ8xCzY+ubkzZjchtU+7krAsuKKzjTeFMOWtQ7zgMg+tn6sZrokykDQRtUawiDS5OJYnJi5yqQU+bLgyOEupI7hCqVO0N7V+MiUw3CGPsuSzcbPIoTw3" +
            "NSI6qy8snqybLfI0K6ycMTQvk7BmsKE48rhSqLIk0zQ1LoY2jixlsDIvaDV6s6KwaDFvq8wsRjAeIsMmUavtLFIuXzJPJswdEzk7sU6eJzmjtZUnD7RWNHG3" +
            "jDCmtF2uSapoMlScpSoeqNg1vTUsrQWgujGCNTS09C5EL4izg7G6Mc0mNakbsmExoJzDLWIvsKz6LRY0OrGRLgC0QbQhMGQpKrO6sZc00jhktSC32bPeKeut" +
            "UKx8tE+x2TPXsR+6S6wiNPm1r6/gMO+kHaxlq+ojoLYhsQUwWy7qKMe3GDB6oPQyIDifOKI4trY9s7KwKzAQNBWuVCz1Liw4UTVtK6qs8TQ+qIyvMDNqN6a0" +
            "zrV9Ne8wai+aLrE1/S55M2w0sjGSMIYtibAMs8crCK+iL6k1urXlFjmuJzR6qmi1tK6fMi+00DCitLy31rKItY00VbgTqyo4hzbIMQGyxTA3tLw0frSTMYu0" +
            "AyUwMCEtnzeDLdWv9DSRuP4k7LIjsCkrgyMLstep67P6qNEuTiFFM7kTvbOXqX41GDS6tKA15rIEtSgo66zhKUsyQbYttR80BbQZtXQzJSzQLTw2mSwzt6S1" +
            "mjSALogvx69XtJC4PSbHMR6z+DT/rD6c5jM1KwExjLZDN7AwNDXiMtuxeSBlrsOxaCkVOHSzCi4AMZkwGKgEslEw27A4Ni2xNyA5sEmxFzArtJq0Wq4iN36w" +
            "OShqMe4oE7AOsGEu7DBjsli2WzWQMG4oZyVnsgueNLBONUGwgzAvsfIwzxzYugo4QrIHKb+zmSycMNizuKcDr1EqzKUDsgO4gy4/s60sLrFcKTs0DbOWrey3" +
            "27LEqAWyH69SKkc07DJsqAQt+LdKMJW4TLBKsjoyfatbLqsvuzR0NtivIiYeLfMzyLIxOKGxdjURMQUeo6viM/cy+q0QNUWn6rjorpGt7LE+rRkoEy7KuPQe" +
            "JjMYNYo3uqnrrL44pTYCM9Suna+mLv604bAcOLU3ijG2IxC0JTuNs6+s47bGr9AwRa0XM7ooCTpupKAa6S2bMBMwLrAEuWmzETRRq8ezA7VLsYEvWC8vJDE1" +
            "FLQBNmc3GaxJNlW5DzRALje4e7DzsxEy5jClMfQtQjglMZEr/bILNvU2AjOmL/wwGzOqMIcvxS+kLaesozXMqFe0prNMMFu0qrKvsdkw/SxNqOIsKLakIzMi" +
            "v6rOseshNJ8+tbU09yoFNcUud7CJMX+vsbE8sxqzlTG3LY+rHbCyr6MrrTAlLlIw8SWOLD+02LE0NiQoNzZbriepCqJwJoA0HihiLk4wXbHzNwIzCSUnMD0q" +
            "GrNlrrqsKTCIrWkoJ60YL8ewdDLZqw024bMQrDU0yjMsNv4yxLb6tSgxizbpr+GspDXYLJy0cLacNh4wap9TrHIpEyqcMBARhy+vs7uaxqWcLCQ0UDNiLxMw" +
            "DijPKRk4JzHDqA8uZ7ZEM5QsBzJLnu01fCxEsMArAJhiNKEn0C8lrPm0srGXMg41orSeryUpP7h9N0AwYqy2uuO0XDbruzA0kjo8Lm665i62t4c4nTKHLvE5" +
            "NCpUtw8xAau7MLKfKbk4s2MtK6/fMjm0PbbzMlYxnx1Us+S1UCb7NeExOKnaMDu4Fa8HNTmxhDExrEqzJrRWrSCnVLbXLh6PwzDgKY80lixtLlyyzzCkMNM0" +
            "WDSYOMa4ILinKk+wgbczOP8k47ZQNCMs4DKntd4xVrOjro21ubR6KYYijjEJMrS1WLMlM6Iwei3mN4K65a0uNKWs9C77uJiwtqy5FOovgjhlsyy0irKIOBwu" +
            "iipLuGqwJrRQMDCobTWsLBAzwLRJK54vUa00LvU4+6Wgukurt60YMMYzRzCzME6uhbHGLkAsoq7krMQzDiXVJqKwajXmM8Cv1jPuM/IwbjhHtZIxGSOXNEiv" +
            "NTbVthGwYavrrlGwl7XkNPq2KjXBueqz6TMqOEQ5o7jduAI2zTR8sVM6K7YWuDizT5+osZ+1/jLWL+mzC6RhtVAxi7MrO2+vyi85tD62pDT8tUc5R63QLoW4" +
            "ITIVslawHrcStaQxVjSXMKEyU7IeMYWxKS3sH4ozmzLJKA64jbeANBs21DWEtJeupbMFNyehFilXnzmrSrhJJSI2ZDQMOZm2KzdMteu2xLSwreSz6bJqtOcu" +
            "srFQOBqx0zdDtEm12SqUOiAvU6+gtyMwHbVCNKqtzyz5tKyfPbi+tuW0uT07NK64TTgduVM05jWYOHe10rM0urWyLDyGMV4pSzTcKjM2Ury5uUcizS09NsEy" +
            "iK87MHSyODQ1OKIsQJQJNJ+0bDIgsYGtBzVFtYUrHSsutqC0HrATM4ytbjDYqYewmq6nsru2G65Cs2qxEKsFtZAzE7mzP3Y3XroCN4a5dzcrtWc3iDnzNhs1" +
            "PrRHLNKtlDmsNF8xujAwt5yxnK58rx48A7bMLP+o37bvNT8yDDGPMY4zI7c2uSmzoKVitBw7DDu9PgK4ETU/sJY59bBToWQ8KbYXq9C6i7MANQU0qTostVOd" +
            "ULgDsSg4MjWPsrqpbSz4rMCwPzNOo8qqYrSbr0qkRjRTLjMlMzDjJvUwh7FDKVaxkjN7NMawLTeItckqsLQpskcyprgjtWGwZCovJ4c2XiIsMNy2Cra7ub+3" +
            "NzTHqaG2UzGnNUuoTbFvsRY4xLc4rO64Ir1zpsEy7LaEOrs8/Te+NL22+TK/Nr63LLzJMooukK6GMgO4UrN3tvy7TrYVrYUpXa5GpB2obDYNrOO4WrS4MXqv" +
            "O6skN7K0ybKyMjm3GqvqsbG5Vrf8sEoviKxJNRI06LEKM222B7HKM1awJ7H8sdqsuSW+LSg3ArDTN4EsmjXFKuwqSQ70MdsuZLGoNZ4nwbBTMTquC7KUMa2q" +
            "ODCrN52w9jaiN4iym7agKpIye7LWNOcq0bCON5m4RiVSs/I1uza8tCa54Ddiq4gx5zcBOQm06DCUJ+EsZqksLHgu0Kworf60SK2+JAOqaDNFtNSu6jHxrQOx" +
            "FDXlsLUrJjV5Nd4kYLKEt3O0wzWULGu08qSktbuzCLHnrE8u/TCvuO24RzW6Ovg1tjS1POQqHC50Mtuw2DDItim2XTC0tG+3nLYILectobT7K5OY3yzONlq1" +
            "JTqGNZg0rCT0BGE3mjDkMey4OCxlmYs1BrVztbK5lzU4sCM1h7BLLvc03ai/NK2uQ6s1Obm1kzVwrXawGDKmNByzeC59N4MzPaVLK4yuUbjeuGgouTGzq/Ww" +
            "T7D/uawwMCSitUm1OSeDNFO1ELaVtPEvBbWKth01WyXQtRGxMrC0MsMotTQMsSu1azdLsuktCDmcLHMyabgDLGm4U7mgNJ6prjQYthavWxzHMrIt/izKPKgy" +
            "dy3FuccydbJNJSKuQbnAuDY6+iNas8AuErPJsPK0MadmtC07VLHBtNCvFb1QufuxH7i3tnq0LLG+LPguXzCyKGK2TDcitOauX7TPsYcxXzQUOuOuXqVkNCQs" +
            "L7zOtVkyU7OCNrWwt7QCMDA2XLJ1MQQwYDN6NGI3gZEiscWyTDH6LhWw8zOrOSs17awrrVW2ujPVNve0XzSnsi05CTm/tm6zJTgJJ2+zGaipMSMvCTWHNLY2" +
            "Y7MHNQQ1Zi1HrPSx1LBvrHWnVTSUsC4yKzXltPs85q8kMXOzvDHGq+26Sq27r2auhbFRNLazWCykMRGzTyOYJek3H7qsuJyybqecuM43VzOUMAM1Ii2ft82x" +
            "LCmTLSa6ri1bsCQzjS6ZNAk0fq2iOF81ki6WNj+0ZrkiNN46G7ZyNNq3LDguMuWzHDEWKD85hLWrtcaxizjyOc66SzJfrgQ31TT3pq4pqLHGuR4m+zZvsqOv" +
            "JLVYrXKnODBmNWIwLbeMsRMwbbFtrp025qT2s+E2AS2NshW30CQ9Ldsvd6hstFMtYS1sNO0usyyJtQovsrhgMQg3oTcRtcm5pLHQsOEzrrZxtbommC96tzY6" +
            "fLWANCy2jjPJMsm5lLa8NWy0BzRlsBqnvbPCpsA0yKSgsokwBpyGMU+vGKG4LvOvHbFoMIa5zbY6IEGuY7g9MrmoETRWNegkgbdDNa0z2jfitLIwCbMlNxO1" +
            "4zCpMyo0BrJYKwC0Uaw5mBItdbKbLdW2gbTnLnI0brFOqZurBaksKFqzmStXK++ymiwdNOkywbZzuDcmCyjXs7UvRDL2NCa6TyTFNHI4/DXkqpOdVaj3NL00" +
            "eiyhuVW4ijVEtGwvi7PTKi8yxSLirugzDbjSsg8vODSRMtSx+7JstXAyayslM/4wSzGQNn6Guy2CLS0oKjfeq7Gy3rXyMwU3zR3KsdAnu7COte4tgLQcqbYu" +
            "TCp2sDiuBK+/sSavcq3gHBwlMjWSLTYxDzHjs+Osk7ZFKp41nSjdNH4zObbaM0211qjJthM0batlr18VX6uoMskmK7a4J/M19zKcl0Muu7RprOg0ozjQNCQs" +
            "ea69rNi03LRNq7Q0O638slYxJTBLugEt1DSwsWi59TAgqXK0PbLONVSutLYAqiOd0TEILLiyDjdcuIazNjcONo60XzaztZIzojA5tqovi7A6O5gyebEOMfy4" +
            "qDbiMsOwbbjIuMQ3sLQHLJq88TG1t7g6L7GMOKe057aFsOK5erHcLmE4dy21ueMzPiwtrQE01rZmMZSxQKS7H782gL1PMr65i7HAuQ85DzIltU0ovzLCMSq8" +
            "7LM6tokys7DKNfc6J7ZMNa0wjDYSqA04wawqN9ec0bbvtXE2vC3BNf0sRTkgNTU3MzMDN0IhZy3csP4u/jadsBWe/JsatogyOjbHNAS5zii7qDav6qzbM7Wv" +
            "qTCbtluyQ7D+KxA4PqPrrZi4irSktpM0qTXusw0vZDW2oza0Xi8nqba2djO5Nko62DYRsz20a6y8tqs0CC0DKW67dzSItmg1NzWKt9esGbBiLdauDKzxNVin" +
            "Vyt/NLysFy9dLvY3/DL4LQswE7aBNVwslDiisSmw2S/DLremwq7Ct7ac3C/MMqgtla5xMIwh/7RyMA6w5C+1NOGqm7PZKyisqS+0Lok0vDAeueQw3rWSMJYv" +
            "HDdHs3+4O650KjuzEbsVuNAwlaPQMoIkUqsQMCKzDpEMsn+4IjemNMaxv6eyqjm5rTX0qZwqTipMq0uqvrBjry+x37ZLNaqxhbNzuWyyl6VRt7wxiayfOGgw" +
            "garKmyg1nrVKMQssUTTitTQ0cbBHsMGuXLVOtFC3/Z91uAq1+C7JMqS1SbznnHquH7QLPKAwxzceuEm6Rbb/MFKrsjU6HSUy37ksNYs1vTA6ODYw2Sp4uZk2" +
            "K7iVL5A4LLyEulYzoreXrZs21bw/uBQ8NbDTsi6zP7gatcQ5LTjPs6KviZgXvB246jgoNU04frCjql60zyuatDkr2rB2tXMtEq4XNjUxBihKqF44HbjJMQi2" +
            "yi4YL9AwiSwiNeKxOTXlMLgZY7V7K4Sy+CpEsam3ZTS3s9opyrWtuV4yYzSJNR45o7YEL0S6yi1Br18896KuMM+xxCqQuY+l96xMLcOvI7l1s1Iw97aFtPqt" +
            "kDbmMHgnpiQfN5gvMjBUN5w3K7RfuwAi/bTuMpwzSbmrNSCtvaz0ttm3c7SUsQ4s2CnNrpM22TS8Izqpijd/KKWwpqyoIdKyrjcmuROz97Shuls3k7jfr2mx" +
            "M7jtr2I3MrBMMJStDzANNQ80VLBAtnmqAC3QIqUxY7N5JlmsOyhpMkYyL7M+NBOw/Ltht+2eHzk9LMo2DrXksbS097XjuQ6tero9Nri0mrqIN8U20zIGtoo1" +
            "ETT/Nti2aDZANBg0ZyzdMBGroKWyKoA3RDMFtB6eGTjqqm65EqRRLYC3ujDUNR61NCofNTyoNbHRJEKteDR3tAe0XbAwoBQ4vS/7tUW0pKveNU8oqrnNuAK2" +
            "Ja8hudc29DKPtWQ1obXvr+45AzO3rOq1a6hjOfg007ertHWyBbCmoLK5A7nnMGwt6SfJM68xoC7PlHY5crdOORY0Wjh5Ms0obq61M5M45LDxFe4oe6RwrWo1" +
            "FbWBLk+17jueMO4zfjQ0N/84QjKNMFwwL6pZsM80uTEpNAk3arVZLaasZSuWN8O3XjEHNB2r361NqfIsYyiQNegjvKfvsjcp5rKOAtSwzjHEoPG0bLRKNA67" +
            "QTgVuHi2uTHBqqWttzIssmq2Zh16tegsprnttx60e7QmNoC1srCVOKE1JiwRNls1wbTcrCGvUKxNOVk0r7gDNw+t1ba6sQC8Xbblsy83sa5gNCmnYK7xrvm7" +
            "WLXBtDc3Q66irimzqLFwsEs2VDSLuN62vDaUuKWpxS7CNxYxkzPSpE42HS7ltCCzErJMqPm39TmQN0uyJ7J3r3cpSCi/s/GvTTUQOQWwCLQBNR2l57MssJ2u" +
            "tDl0vZG3Zyx0KRgpMzC4qCKlgCzytd0tAzLKrYA3BTk9qCKw2TV4MBAxoyrtNZ4qAjUtsuIoITB5tR4x/DWzMSSznDWcMugttpjBrFEpKTenKQQs0g6NtHm1" +
            "0rXCM3I2Lq+zqB6yJKJfKLMxMzh7MCMz+a19NmY01LFEqD2u+6lgNzAtbrAfLJSvS6ZesdWwNjjWLJMpE6V1skKjADTctle4dLYBsRE296/lrqw2o7MMs861" +
            "rTLAK5+yvTJoMjE2eDZPMcW1vyrtsxAsP6zHLU2zprURNd03M7itKH65uLaHL/k4YjCgMP+4b7e1MxA4I6qtNtK2arKoMI4wZzOQJPKzXTr2tMM4Iy5LsHSu" +
            "OzROLBAdpraaNaUu7zTuqos0YC20NDU0ZSE1skyr7rVkMJQzsy/KLFOpBzR7sCIyt7HvMZwx9CxtrVYsXSQNsUY0dTQPrNoyDy0msECoazThrSyy4TNOrA8q" +
            "fzQcMugzkyE0M3Ev6q5yr1WxJClcMvuuUrQasWosLbGzsN+x9LirOI6xEDbwNpO2bLZVLNmheboONkg3OKnrtTM2wTmvu+G8+Dd4p3G/qDN+N+80u7iVvCuq" +
            "bKiyOw+xCzYAt6G87DbILEq8qK1pOmGlui5bvkkweLEUHSSuvjDjOt+00LrLNPw17TYTvc6+jrssvvYz4TuJOQcytzPeuve4diRcuEYYATo+tDg7d7pMuo06" +
            "Azg2so2zKzfOtNU0vrl8rR08ey3Ur7i7njjrvUy84bZBOF+7ybl7tMk4vznVNAA5FrbGu1W5lDNyNI+6D7idNMe0/jzmMA05o7qAMagoLyw6N8K8P7AcvVUx" +
            "dTUhNg4vDy4hsoW3rLSuLL43B75IvF43jTihuE0k97h/uO8847RVs0K+X6v9rFK/3rgBKuk1Qrh4tMy2uzrUNk04DLlkvIw4giQhumc6/K5AOPUyyKoCNjIw" +
            "7bANsg==";

        // A hand of each pose from the photos nobody trained on, and what the network makes of it.
        public static readonly float[][] Hands =
        {
            new[] { 0.000f, 0.000f, 0.383f, 0.219f, 0.501f, 0.607f, 0.051f, 0.781f, -0.389f, 0.896f, 0.494f, 1.417f, 0.559f, 2.097f, 0.534f, 2.526f, 0.509f, 2.909f, 0.000f, 1.460f, -0.109f, 2.194f, -0.264f, 2.669f, -0.381f, 3.077f, -0.404f, 1.285f, -0.647f, 1.487f, -0.552f, 0.990f, -0.427f, 0.635f, -0.729f, 0.968f, -0.898f, 0.965f, -0.760f, 0.604f, -0.591f, 0.340f },
            new[] { 0.000f, -0.000f, 0.647f, 0.409f, 0.919f, 0.985f, 0.850f, 1.552f, 0.736f, 1.974f, 0.428f, 1.495f, 0.430f, 2.406f, 0.426f, 2.939f, 0.406f, 3.342f, -0.000f, 1.481f, 0.070f, 2.454f, 0.086f, 3.037f, 0.105f, 3.473f, -0.393f, 1.373f, -0.311f, 2.290f, -0.254f, 2.858f, -0.185f, 3.283f, -0.761f, 1.176f, -0.771f, 1.839f, -0.723f, 2.262f, -0.655f, 2.613f },
            new[] { 0.000f, -0.000f, 0.492f, 0.294f, 0.892f, 0.704f, 1.218f, 0.995f, 1.358f, 1.338f, 0.323f, 1.649f, 0.652f, 2.081f, 0.942f, 1.838f, 1.103f, 1.537f, 0.000f, 1.745f, 0.112f, 2.451f, 0.320f, 2.919f, 0.483f, 3.329f, -0.325f, 1.610f, -0.494f, 2.310f, -0.522f, 2.810f, -0.505f, 3.258f, -0.598f, 1.275f, -0.954f, 1.742f, -1.147f, 2.111f, -1.275f, 2.470f },
            new[] { 0.000f, -0.000f, 0.868f, 0.469f, 1.311f, 0.951f, 1.588f, 1.328f, 1.599f, 1.740f, 0.412f, 1.582f, 0.586f, 2.174f, 1.238f, 2.053f, 1.539f, 1.849f, 0.000f, 1.576f, 0.102f, 2.291f, 0.966f, 2.159f, 1.418f, 1.923f, -0.386f, 1.508f, -0.336f, 2.240f, 0.607f, 2.165f, 1.180f, 1.932f, -0.664f, 1.356f, -0.223f, 1.873f, 0.543f, 1.921f, 1.098f, 1.825f },
            new[] { 0.000f, -0.000f, -0.576f, 0.399f, -1.079f, 0.953f, -1.554f, 1.269f, -1.972f, 1.401f, -0.371f, 1.529f, -0.507f, 2.001f, -0.555f, 1.622f, -0.521f, 1.235f, 0.000f, 1.553f, -0.097f, 2.106f, -0.237f, 1.725f, -0.223f, 1.348f, 0.374f, 1.462f, 0.357f, 2.093f, 0.167f, 1.806f, 0.131f, 1.439f, 0.754f, 1.299f, 0.806f, 1.803f, 0.553f, 1.703f, 0.395f, 1.453f },
        };

        public static readonly float[][] Poses =
        {
            new[] { 1.0000f, 0.0000f, 0.0000f, 0.0000f, 0.0000f },
            new[] { 0.0174f, 0.9822f, 0.0003f, 0.0001f, 0.0000f },
            new[] { 0.0000f, 0.0000f, 1.0000f, 0.0000f, 0.0000f },
            new[] { 0.0008f, 0.0000f, 0.0000f, 0.9992f, 0.0000f },
            new[] { 0.0003f, 0.0000f, 0.0000f, 0.0000f, 0.9997f },
        };
    }
}
