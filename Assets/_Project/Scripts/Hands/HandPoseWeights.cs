namespace CardboardXR.Hands
{
    // Made by Tools/train_hand_pose.py from HaGRIDv2 (https://github.com/hukenovs/hagrid). Unlike the rest of the app, these numbers
    // are under that dataset's licence, a variant of CC BY-SA 4.0: see THIRD_PARTY_NOTICES.md.
    public static class HandPoseWeights
    {
        // Each layer's weights, input by input, and then its biases, as 16-bit floats.
        public const string k_Layers =
            "AIAAgAAAAIAAgAAAAIAAAAAAAAAAAACAAIAAgAAAAAAAgACAAAAAgACAAIAAAACAAAAAAAAAAAAAgAAAAAAAAAAAAIAAAACAAIAAgACAAAAAgAAAAAAAAACA" +
            "AIAAAAAAAIAAAAAAAAAAAAAAAAAAAACAAAAAAAAAAIAAAACAAAAAAAAAAAAAgACAAAAAAACAAIAAgAAAAAAAAACAAIAAgAAAAIAAAAAAAAAAAAAAAIAAAACA" +
            "AAAAgAAAAIAAgAAAAIAAgAAAAIAAgACAAIAAgAAAAIAAAAAAAIAAgAAAAIAAgAAAAAAAgAAAAIAAgACAAIAAAAAAAAAAAAAAAAAAgFStxjH/Ngw0q7l7Kk42" +
            "QrUoKS26JzKIsZO46SJ7reu0R7UDNC6uAzHZNMq3qTdIuKAtXzAcMuWyJbSZtCi5wbKNJou0VbA+MUc7rzjgLFGqYrXZMzc1TDajtMAyXKSwNq+zQ7iJtPKh" +
            "rTXRMJS0VjAtsi8smLW6sRy7xbX6tzAuCzP4thCtTjMRsXM4jTpMLgs3azVVrM6xsDV/K4ykGDkOtCAp/yj7OSg4Gq3rMSI71rFrqiSwKrBRKCQwwLOisIex" +
            "TK3Jsc4uprN7ugul1TLMM+a0JjcPsWS1iDI1sSO4NKqWrJYYkrr5OjUzJ656rWGsbp4iuUue3zHqL8oxJje/MPk18zVrMhi2WzPbtB20CrEVueIuV6nzrQCx" +
            "dLBQspO5AzokqWK3hTPyruak57AQNPCsjbKnsQy2qq4pt1KtbbDksZ4sDzf2Nd0ygLA0N+O0+DamNR41HqjrsPmieygipxm2mi2tsnI35TAdtr6nxLPzLysj" +
            "SLHluEWz4rcMNGmrjq/gsUMs0rNAryg0sSzusOo0IzHxsYwwlLPHKQExxjC5NUq4TjWgMyg0tq5tNLMrGq7XJgW0ia7WMLyp67YpKCgzIS2Er76oUrW/McOs" +
            "DTRWMAopQbFYrPs3VagOtiMvJCg+OHS5Wy3EMq+txq4atCUxTrfRsJWwcTUEr9k2LS+9NW0uujj3MdSy4a9qNt6zpyhHuEGwFjM3MZazXjVitGcomSU2s/W5" +
            "bC04NYOxpzAWuVy5ujQ4sykW5Lo4NNgyObXJMf4nZbX9s/mzgzrlrjOr0SdisagzObM0OIYtMzmoJ6k2QbY+Mkwt97XZtYCz77KIOPspSi6UNJgvYRlGLvA2" +
            "JjVUq/Qw4rlTs7WyfqbsN6SwxTAkLomkJTPmK6sz67DDMfOw6Cm2MjgxZrp1LnC4vS+RMniw962ZLE2xCawrNMsuGDS7NnM22TcILRMoCLBusVwlpDbJMKij" +
            "3ayuLIKy4jMFMB634CZute8m2bTQosWxjK8QJxyhZrqmsyIsc7dmNSM0hzMMLWA477UHNiA0PrtIO1o5PrXrNMI2yLhHvNi4HarnuUA0hi4XMhc65janNzo6" +
            "RywQLuusrDTwspk4nTdQvMOzbTdXutWxiROgvVA1ajJRsTY0iq42HGotOTx9Op02YriyLhM1nDMPrJO7gzXSMXo4FJ0rJwSv9LVVtCosGjFWMusgMTWrHA6x" +
            "RjRSsxS567TVsWi7Y7IbsCy1oqtLrfGfSjauqKW6/LCqrGYw/jJHsL41KS49qhKzcikmNdenvKvVpTU10S17tnKxji9EJi00EjYgrwG0krTRLLsyzjk9MOW1" +
            "uKotO0mzT7FiMRi2lbJtrvgosLiBLVs3AbbluK68wiwfOIizILezqAC3XLdmvAWwODaEsqa1IzbLOAU6R7TCuRc2HTRQtx03UzfyuOQ19LMlqMGubC8JtDsl" +
            "yTgpOq085y3Ztb+0U6pGuEU0tLjLNRi2AqpuoBS+/rGqMyMyADKoLCswla7PM0G0OalauHq44LllsJ+qW7H1tuIkUrfhOeqoZTe7N2AsV68sNYWp0zaxLKCq" +
            "MDFLNp+u1jNJrTa5/LS+rbQzZTQ7rC+mRi/HrYSzba7pNCC3vzOctHeu0bbstSCwKzILNbE1ODOksKWxtqPMrFg3HzCotBGy0zJvszksuzWEt0yzDK5zoQ21" +
            "nDTkMJo47bpitiyrzrDNuAa2jixGuV4mq6ves/+37rj1MTQ2DDbRtVovvjPLOQc3gTFMsG4raa6NO3s5PbjFtRmwXjbQt1K1nbGdtDcsuy3ZM0g4FbZgMRUx" +
            "nri7sA+uaamAMV+nHrQitRS4VzYIsQIz/J+nHpUwATiEtPmqzyyEs/mr+6wVL+k0+DGQtJMsG6gaq7WYabb2MnuvEzDfM1w4gCzrtQcoubQOsgosPjXQMzq2" +
            "GzP5LrAtHzjZJtA7S7ButWQtpC/oH0u04TNdLCs1izRltsQw+q1hNMKvozSKriwy2DS4tAewmzLKKIexPjaONtqkGau5OKkvQ7tpr6aw2zUILa25O7QGMsUo" +
            "MraMrn2z8LCiNeorTTB/tnYr4zJws240sZw/tCculSoaMGkwOrdxNOW16C0LOPG4NLBvOUUkEaC6tGOx76wUMdy117LqMS6xCjLtNOUkWLdENwKtYTKHMhEk" +
            "qDR/qRE1IikCLJu0iasih3Usz7AWLKsxLTZlJ3MzGbR+sBA3eyVEMPOtUCz7sQiyvbIvmdssZLK/sEgtJTGWrUEwhTh8tdqvXLP2McYw6jIPLVqxZSnastg3" +
            "3TF9M/aw4R+csMmusbmtK+2wlKl6NUYu1a/BLJG57bRlMqOzYrT8sFuuXqdytFq4B63EufSvfBnrJEy4TzgqtEEuXzMeuZ4sMSunOPEyG68Hs4q2MDghONU1" +
            "Za4GOm2u37dvtb41mbpGqUq6VS3KMO21uix3twW2Jq9Tu7WjpziuNfm417g/L92xJTPBuOMuWbKrMjk4gzkHMRkmzzZ4sis6uDOHtDc0YjVqL9G03axaNBgx" +
            "F61Vtgy3Dik2N1g0ajnQL2m03zM4NR60Ox0CKem5c7HOHwi0wzfJtJq0jbU/NNQlGzGUsrI4+Lbxs0epfzpsLX0x5S/2sfqobrDDsD80GKktsNgxnDN+JDy4" +
            "7jWnsfuvwrSQrey3+C+bKou4hrPLJoEzI7RHuOGyDqgRuBgqj6YiuKeyj6ueKFE2pLiGKFw0AgAEAAcAAAADgAIABQABAAOAAoAAgAKAAYABgAGAAQABgAUA" +
            "BYADgAQABQABAAAAAoABgAAAAoAEAAEABIACAAWAAgADgASAAgADAASAAQABgAGAAQABgAOACAABAAMAAQAIgAoABoACAAQABAADAAEAAwABgAEAAQACAAKA" +
            "AIC2L/4vzbh/Mr4XizTiJhU1dDHOrFewCzY9NPs6ITZ0t4Ao9bG8tZwqKjHEuLwoqrSFsvQvPLJ+qZUe7DD9KXWyRK47tzM0QrBpLtAqWrPqLnM4CzaTNug2" +
            "jDNgJLIr5LXqM8QwrLEyMSOtvTJ0KMszfrLNsBU41631sS40SDHkrVYywbWNuBq2CbW5tLwyQzCBK4wjTjThMjCzup+NIu8wY7SJNb82iy8sONgxxDKhKyc5" +
            "mCwMNGE3pbHuraQ1MzhUOs8sLDhGOLUynLRiNnOwY6RBK2q0P7QPsrEwCS5hrfcubq4TuUYvu7rasHErt7SxrOE4WDXcsJ4mZak+LUyvpKyVMxO0NjV9LR42" +
            "bLInsw+vey0jsUY4Wi9uM202gax2MBA2SjK8rNCunDIJsD4ov7OuqK04BrdUMhmySzCzNDMly7SXtTK1jDXBoz2us60AtiwyITN4NBy0eDdDsQu0LLTasJwx" +
            "bLLyrOAqhTQ4uOA1ZSWYNye6vzSGs9yjHy0lN4Gjb7RiNQezKakFrIcwCKyQLyg09jPdr0myBrd5NZgq1zJxKs0wVDOtMvOwmbSasTm2pjEFLvojUbaxruAs" +
            "HjI+tUkuszCfMJexLypErGEtpjfws/OxNKByMQ+1UjIcNi4x67Rssv2qBa89MVswIbKBLqO0EqW2HKMtpDQ8KoWz0rELskUoErA6LW0p+7T/tHMuOSsjLSYs" +
            "By7cM1UwjrOctGq0eJ5nMa2w8LdlLKq1Pyx1tMcy+iozM6w3AjpiMyy0H7GyLOA4CSyrMKmejqyzMKu0wjBHMLUopiq+N5ytWS0CqFKxRzT3tF+varcKKEmz" +
            "4h1tskOwgTZMNIiq5y6ELdA4+jCEMCo1WLTCNIayYzA9Ml2zBDNJrBy5XS4zOQmlYaTWtg8xMyXXspk2orTvtlm1ore0OBwyWSxLtA24gbMUsMG4DDD2N8e0" +
            "1i5tNaIy3LNXKDw036fJME43gK3GNeuwsbTPNPeyrTRbLJ6uLbUZtvsyuDFUKU4yhDAeoLkZL7JssqItjLBLurmXHzLHpEy0Fp8+pGK4Q7cnMo6wxDMON8sx" +
            "HLbyqLswVCuxNEQyAC5nr7wwKSZWtKk4bbErremwYTBAOvu0fLf5sPW5+7JArniuZTeQtimwkKx+M/c5uKyFN6aqQbjHtSakqrYttFQxyTUCq5Ag4rZiLGAn" +
            "DbK9LNmyqTjHMka04ClKMYwxejZDOJ01HSxCps8s7jDyt1GuRKt6M7wyJbRAMvg2obTAtSg557acLWavfTD6tBgxjyDFp5a4W7qCpKCwXDRsIog0vaGWNzUx" +
            "hK5UuIWtiDdCo6MpGq4Crao1pCxSLp4wFSSPJt83cLASrPQziw5dt6K2sDGipw42US9RsCOsh6iktPczuS5ONmSwArfpNHSpVLDasgusGrjVtPSy0B/gLd6q" +
            "4qIosVcxqS7VsjOyKqq3MfA0ODIDtke1pDOUKfc0IK21NyAuVDcKNiK0dy16NBGwPLG5MCI3tCFUNcWuYzMlI3QyU7HFrs4uO7Vhs5G4Gq2RuU0vuzLsM+i0" +
            "HDbbrH84pTSUuFCyTqzYNAW2xCs9saU1uzvVOC6zBzTdOc8uO7TTOgG3f7CBN9k5pDUTroI6EzAJM2kurjXIuDOqlrA1MfgwgazxMsGfF7ZEIDI1Nrm5tHy4" +
            "SbDrMdWvEC8QNWmwgKsMta4sjqy4q6QqXTE9NEsyWjCqMEo3GjeaLC+vZCs2rfow0yKuMl6rvrbwMfy09S9hsng4tjHZNpk18R+XNKiucK4hrrCeLaajLG2o" +
            "bbT1rUWxGbFssOcyQxvMsJAtMS2ItYA2QTNjNME2FLU3K0qt1zSaM4GwVrcSNVgzWLk0sRSsXrRZN7u0xjXksbutqy/yMDe0Ka84MY6zJTC3KemtPSvuMxmv" +
            "ozizM485Na/RtFE00y0NLMq0xTFrreOsQjwqsEG1ey1WMBoz1TAZNowyUjfrr601067XJLEtPCjXr4GrTzA8szW0LDi9rDi4Y7VQoiswqDBrL6ivGLeRN+on" +
            "W7SDsOudPrZWMyQwzaODITSsRrP/OP0y7K8NtmCqXa1cMpUuSzGbMhu0iDFKtdkxoTJSMpq2+6m2tys2fbSTKug1ZjT3NYevjy+NObqqL6tZsKWwzC0GNBSx" +
            "ZLRJsFys1CjgNRmzvzSCLvmsQyihICAq6ranM4S2gzMvLh6xgSVwtGwyTDD1tIY4vDRXMzc1/DBztm6vDjJbsikcmrV6sVwwcKwlMzw0wjXYOHyltbEkLp+2" +
            "8KvDrcq5US27rPasKSpts3g0LrVTJT0vfCrjrJit7jGqsE847istKgQmrC6LL4uyrCS6pKOwrZ79LTYgHDdvNJurDDKYsaa5IZRHsKczyyixMBq0OjgHtmK0" +
            "YbRGtBq6NLLnNSs0HC9QrHKpSalTuFO0jS/UMR2wtLa5MRe0AjC1svOtxrIXnhSi7q2Cr1GlKpNAt1aoPBxoMJkiqzPktUCwXCVKtb0xTjSXtlExw7BdNOYz" +
            "G7Q1KAa0bimisRKyP6taNlO0sasns8M0FjZVNeC1grrRvImoPDzBFymwNi8jNNG4bzkEMI21WzOjtDmx/7avNXE2/668tNI41jFLpiw2ojQAu6SmxTYJrcO0" +
            "yTD8sE23ir7atdW9HLi+tE82hLaDtkc0njikrIYsGDcbrpY4NDN3NS08fTj3NQC5ya12ONAqbxxRLu650CqwNf40rKNeNL21f7LhsDmuLB7tsLy4G62iqlMr" +
            "eaPPK1K0q65MtH+0+yafsuwx1bBgrTWwHLUCtOYvA6T6MUg0yDMunp+mZ7AKKUkvabamME+xmzD0OFOyLbFJNUwz6KcKOB4wWzM+MYAvXavgNF43n7j8MHsw" +
            "JCSVLlwyQjU+IzslNbjpswu5W7kVpG01Wi1ts0otmakXso81G7b7sbww8LjQsGSleDmSsrIzSrLhOeszLCxdNcYrDLWOMPOi9jW1rPuw8QztrdMsA7gOtFmz" +
            "GypuMQ0q/LWjsF+v0SA6kvOsZykdKHEzjzCPNKStLyTQtk40u7XMLWipCyISuMSuraKBsSKwKjLvLpI2tyxJsiAuv7AcNkG07rDktesumrK3rEetkjQ/tRSp" +
            "VixrMTqyEzSpN3mtdjFcL9UouzGPmyczl7i7uKcWKrGLM3sqhLHFtLYu6i93tXq0jzKiJWC1PS1oMeu14jPhqNMkPzSPsPCwdjd7qgK2BTOQLIGxd7TOMdku" +
            "iS3nLbwyzjSVLjc4EC0OsDYxlzRIs2K0UaxQLD60VLEHp2elHyuuNW+0dDXPtwSgqDJ1tmio5SlEpTC5sbHDuEKpjDVmOEQvdTKqs1Iy4SzXtHO1hSsOKAsz" +
            "9zRUtewwOCYArNcvbbaNNVUtAbUdKSu6CyuOrUa4SjIvoR+0SbDitPKsGy8FNDM4NTRILdSlgjeVNP0wZK5yMaS0vrPxNJmmnaraMN4uGDBpNn4NvTOeOOAy" +
            "hq77KqAw2ywrsas1MiS1tHojADg3M9Uv4bfhKt02z6p0LFes7rCQNKW1tTAWKHkxprbYKO8zJ6cKMgI0zDU2LFs1HS18KsA0PrC4qxcxFjd2OZU1zSyiO0g6" +
            "ZqycLRE38Lo8sfY0y65dNPYuXrF+s4g5Lq0+s5Mm7Lcmtrox3bQUtNg1V7lIuY4xrbTHs0KlIzcWrqw2BbgNsNC3NbiLsOw54akiKB01VC3Bsgi7HzDWCBa6" +
            "yTp/NUOzcjFzvCa2Qa23sjErEKIrtlC0QSxKLek0KK5+NdAxW6olsEkzFqZ0N7QsWC8FtoynSLM7tZQsZzC5rj2ckzBlMuexpDfqMqcte7Q6uccyZrgjriWx" +
            "ULivNUuytTUxMGApFzXLLEMyCq7TtX6mry3np6u2XTDHtHsmebReLOotJDICOJEoHziarnu1nTXrOA62njjItVo5KzQMtGKz6q1prNeyxrK2skY2vyzjsa8x" +
            "YLakNOg2YaxBrXaxvjNTtu4xcLAfMIK0jTL8rFmxo7HTqWK1pa3pIKC08K1rN5+jKbDpsfuvpy3cNAWn2ikDNZCtgaypsVQwmjgyMTwWabLeMNox8bdQOQ0r" +
            "0rSosG45FSxgLTAvrjEaLiWgFSdGrz64ry+aMwO1ai7LNLuujLgiLQg3XbWiMq23krjXrkk1Bro1NuAsBziWLuMyxjcPuuukJ6utrUmcUyCWN9WU1S38MWS0" +
            "IjIeqRe4fqyKKPusALgrMFmpQ61HsVYgVDLJM+AwC6xQL4OwlDMOmt4pT6M1tKs1ya35Nvu3M7nXN+uuQLT5nKMwm7oStb6vm7DKL/SyibHJNnq6ZTkQq+uh" +
            "LTciNmcxhriSMH8iMLd7M8my7DCTOIGy+LOlsaK8LKTtI6c1QTNSKlG0F7rkMnO24biwpL4zLK76sMuqnDI6pMOxQTSbMl64brRtNwa1NzK4vKSvNCnrs5ow" +
            "pye/rKMtmjX8uyUrGodwtcctnSTanPazXzjALiGvMjdBOOyqSJ2CrdA1YC41piAvXrMONJ80Pbaas4W2DTo8NEOzqjBspy+0F6k2tfq01qn9IvS1cK2sKl0t" +
            "Pix6uFOt7LQPtdAvvLSDshypALoaMFmyw7NWK/IwWLmmuDq4KjIiOOY2q6HjtSs1dzISuKs6KjXZLs81sa4quLWwUjhzM42xY7owt6a48LXWLYqxmSwiNG6q" +
            "Z7jrNbstnTGlKsq1Zy0cNx8sCi6RNUM2NDTgrSYyBDI3Lds1SS9XNPOtiK0uuKKzlTcxrviwQjXOtbQtTzYXrEAxwCkiNKCsNLBYssKkEyguNXWsBql7IU24" +
            "mjMiOJy1UjgUOGQtXrqLsmI3IThluEQ1ITeFJha2EKY/Nyq3aDXisEg0Jyh/tAyxdTBDN6gyBC1zIvwkcjRsLy8zqTDeM643E7FYNW6hwDSSqtaz07BPMUau" +
            "jC/9MsEzWrR2M/suozVBsGe03bDmNe+q6DWctjIxmSYZqVKp47U3N2K4gDY0tiS5IbQvuIgshay7tJaf/7Wgszk4uzUMrbi4cy3jsuYwerQXNim0PDThMwit" +
            "tbn9sisvmqWAubMulbbgsR0187h5tl+yJjhyGx81oCwcNu6v6bKUtjEY8rkTtGAvqbPtLSO0bDiPNo6v2KxJuiEk9basMUEtVSvbNHyztDWYtsesWijZrAen" +
            "EbmDMea14S0nNYW04bMaNaIyBzZRtr8p+rPQuCCzujKlNPuyHTQjpJo0lLSUKRQx/q3AsAgzUbettgsugLHztGU0Xrm4M80yizBGLM444DaPsN+2CDFAs1qw" +
            "/rE9ORU6BCz6rvGwoa0tNq0ybjLRtmCngy0kMyQwo6+VrAS1NC05Ml8w2bRPNIis1y5ILyO9eSiIs1Is9C3QrLwwRDW4LKY0oDUqNTOx1rAYuTY3Z7RFqyGx" +
            "PqvvsvaxCa34tomz57HnpwO3Gq9XqW00UbRgs7ouc6eiKRGszZgksWu3HblGMRG0KbLKNH6h1q0WuSebiS88MIww0DGdNGAyOzTgMO8wmCxDNEqtZTEgOMUx" +
            "oK90r7o0lrhCJSiz5iXGsewq+6lhsMOn1DD7sCKwfTJBtIiywzSvsz2zGK+LIyIopzR8LpS47rsLt7Aumy2mtpyotTdKKBg0SLGGtpO3yC2hqiM3VKoXLuOq" +
            "KbGALqIogbX0r5WrZLgdOFIssbYaMgsyM6jttwG1rzAzsbg0KjttM4K2tzLwN4AzvTYdIyaytLTxqmw09bUisLex3qx5ORowSawVNoY0Py03OEOvKLaGORQ2" +
            "dbrdsnUtuDPYrQytuL2frRw20rCqNHq0oTYvLoeok684rkyzi7EeJ2a5CDn8Jgu3lC0DtbwzGLWsKIas8TQJOEO0lK5gsLGjkjTAtaqz2ziptF25OLbHrIYw" +
            "6jiIOrowCLD5Ouy4CzSWNSIxwrIarC2747L6p8SxljUOufG2NDnqJKurhrF6sdsu6rRPqy40HK/Zq1uhb5/asXosk7AjLsO2xKNyLqYuk64DstuxlbTwL6i3" +
            "ljfUL5ixma2wM4wuLLvMLHy0Ayx8tI43t7GnK3otiSfxtQ4nsjb4MC4tPLU9Mi+12jVwLjGlc7HLM5C2LrBkqpy2L7PwM3ivqbRTNJ8tmyuFrPK1orCkNjWq" +
            "K7cNsz8tmLcHOHw0KTn/tdC0LLQAsVS5TLRyt6mp+rf0qoO4IrdnJPKvJqokL6A4qS2vNZmxeLZ7sgOwNLTOtSk4FjaCtJEo47Gbr1uouK4+OKyQ1bZKrKwo" +
            "jyyaMssiPKBTnEs5ILJbMZgzULQ8Nj+tFy1hsv01k7TMMFgYnbYgNbUsbzD8ocKwVy9DMjuqMrBJNRCqkrdcHsIyXDOTs4ey7THpMbWqPrJBODQ0QLj1J800" +
            "IjY6NRYwxTFXrvO5trBusQ+thzBCr3ywNTJnqZ836bLxMNi4grAZOk8x0zdON1gzLTN6uXUkxLj2s4q0KihsvbCwjq6MLpu4PjR/Le282yf+IIO0vzkSrHk4" +
            "DS8isi8097PxLOax7zAvM9KtqDDoNT0uOqXjr1MtCLFtLiezsyfxIDo03TZprVSrjyzDNqMgKy6eNEm1D7GwsW04iTLgrU60oyzwLOUu9DSNq2kfTSq6MT6x" +
            "ia0kMAc0qLgUNSAm0TCJM3m2lTBmLaM4/64+Lss0ni0VrOUcMiRvrSKx06oVNCavRy2NsCI2lTEfpj43LzdiodctryroLv+ykK8EtCS8+TaDJTOrFifBNsmm" +
            "tbQNNDklOLR1OHYuorg+ryopmzgothCxdysBom8qZbiJpnm4lzFIuYS1oC+uNQQ28rWMuKI23jPepQog8zWKu8OtejhXNCcv0rOCrMwpH6t2tWo6FDmeLug0" +
            "ubXJNF4txDXNNE8xIrEuuDgvuDJUNAizvbbHOQyzDC0nNeM4s7Uvs9OyMbB/NNm3zjLVrsIsn4+ULoi4hqQ7qGMsiLJ7L9KuAiVFtH6wPTDntU0wnjZuM+O2" +
            "Yq8itJy01C3qr94wUqxONFmwLzQipzEx6a3LMIswsS0dqdm1V7D4tdKpD7N1NPWsOjI9tfi4JzEUOx63lDT7tRK1bLSGK+KmIh/RLAouPLc0tzg1/C4Hsf60" +
            "8jTaN54srbfKsqSsRqq2Ne8wMraxsVM3CKFouBGgNjTjrVG2EbHpMR25AzQDp+4qQrgJMq0uYzhuNIeqqrGJrhm1tDN+NuI4wjQmtcYXLTeVuM812DhLNBGt" +
            "ILmDm1Q4ya35JC87Ey5rnoi1yLhItjc1FDjeu780MjYkN0q5U7PWsYC4ozZ5FLUiFjrHLJi6ZCvFp7QmY62tgJ84pSxtMyA37bFRNcg2NjFFJdc58Lh+sdsw" +
            "rqv9s/K3pzoLN5kyZzEsNVY4NjWZNVGuWjCPpqszXikgoA+5zboxNvewtjl2NA+7KSl/MqGxYzAWMtu1TbU4sVS1hi4VNL2wB6+ztKqlxKlvMWqwHzNWr9uw" +
            "iTj1sXWwJ53Tqhej/ippqAO0QK05teWwNC33MN2wnrJNOnIuJqI+pksuCbinMTKtZio+KFkw0jHWtqKpGTVetSKtcDZqrIY4YLdopb0yCimjty60OrfpJqS0" +
            "V7DFuQQs3LELuO81RpyqrESix7CAt3+wkLJINHslqzZ/OFg0lx5+qB+xbK//s2SYJDWZNTS0ibVUL6S3NTezMro27zY8OHw0XCt4sb4xvCpQpz60HjjvMLq2" +
            "UzTbqzcQv7BYtQMyFDJkJESxzS5CMqe0XbPHr680t7RlOAc28q71sN4msbMHpwoulTSRMHQz1K9ZpA0xuy5KMI6wfqptqKcuoTIMLbgvDDVbNCWxkTW5Kzex" +
            "JDVqMpowKzJaLUeckjECK3muiC7FLXKmA7HeqN+zAjfbHls1+KhFOaSfojYCrnkMIye+NoM42LUetXQqZ6/5NME13bAEsAs1ADWTMgsyaDMZoAUyCCEIseq2" +
            "NjRzNX0QJbfQsMEf17EmOEGsW67SuoMxVTJPuaY1oTEIsga2orNCNIgwMjGHMNgxU54PJuS1Va7fovo1xrapsK4tjKjqM6AxJzK4Kjmz4qt6KMgwXDMBLhA4" +
            "JKw0qVEr8bV6tG0w6TKStwAz5y2QNa+nXbLEJCkqnzKaKBc5FTF1MFyplasQMmikE7TwrGe0YylKpjI27CShNbK06bFGtEYt/psdqaa1FrKlq02zRjhnJt0m" +
            "iTQYtbEwRanyNIKtyrQgLoIs3TdGMUe0LDBcrCQwDLD+qPcqjSyvs9EpZ7PtNisn1zXTs22xlbUvK9C4MKhGNXokwrQ3rmSi1LVvqU00cLY3Li603jQtOBCo" +
            "6DGEuHuy5rNEuCapTKQMtxI3lzGKMCQwW64Ktg+7jTd8NHsxqqrFtkC4yzKhuGg0JLeCOCG30TQAuhAxLLBdG2syqTkwM+K0cauzMt4tY6wltZYuWLBfumMs" +
            "nZ5jOBUzFa5INMko8rjxN6Y0sLIwuJs1JLJ2NNG60TcrM7U0lLa6MAmxJTCasBK5WiuSsGaf9S/zJOczviiWNho3oq1jsRc30B5qq663CzS7tWS24jAsuh8s" +
            "CTatOAC3F7UMtcq2QC8DtTIrc7gAsvClkL25qfQuADVjsvutQLQJuPivELkQMfe0ESNnsIYsYDY8Fmq2SrUJNRsuvjCgqzQsJjSwNxYy9DDDtiGxPTWVuMuw" +
            "3bAusymv5y1Mtm60mrUYtJ+rxiwztjK0UbLitRWzYzNAOL6z/i4RrmS0sbhStY4xv7IFHMey7I4gMncwvxNILxQr8jULusi5IywLJQ62di5dNIgtm7K5toWx" +
            "GzZXoSgofTnmKdit87QOMOkwNizrGXW1iDOPKVqzGzXXMOu0FrJNqvCwdbjQtAa0lbhqOAa0HK6UujK3pTS7Nz84eriyqsyhPK/ftok2PS5lsRU0XDS5sTk0" +
            "arCdLCewdbYfOB20Jq5QL0axPDA5N12yuKPKrJSqmTWIts+tO6x8MVG3iC0yL/inFiikLOGw6q80tdullbOWIcQwZrK7J+oxLrX+OO+yerV2ueEt8C56L8M0" +
            "lLSSuZK3FLP6LPwwm7gdut2ylrDQrSgnpLFhMre4DLMTqecrLDVssTGuOSnbrXkuODoxtiMtVLCoJSq3vDEzsUOy9DIHuakxeLUvt2SpVjNwNL01DzAYLzKo" +
            "6jPpMKwy3KfHK3Q2DS7nrh2upC16JdMsJ7RBtAe0ubE4MIclwC2nsaMxX6+8suivxjbrKuu1w7GituAyE7XzLM2yMDUnNFA76Lcyoke4wjQlrrW5m69JLaKu" +
            "pTW9rNItCDCxsoKv66wCrdCyvzJuMkwxlDCLMs61vyqENTI1ELF2toQ1IjB5Ll81RjImubkzArPxtTc0GS+wrSowbjRiMl4sETXyuRSebrSuLt60SC/nqya1" +
            "BDKKtWs0zCyFNUAvP7d3LVmdabWPtYuw2bX4rxurm6/ltbmywrgatLU1JLYttJurxrSZp4G2HrRJsk2p7CtguG42hDPipVguibNAp/SwEjmVN+SynzEdPLK5" +
            "wjPstyG6Rq7np3S1v7J5OU8woLR3s4yysrVouPeljbcTrLC0jja/shO4mzUmM5ozPDB5uL8ffjRCNaEtyifkLu2objitsNOwjqfysCixZTXVL+MzlSVQtDO3" +
            "njH/sEMsqjRLNpqwhLV8LLwyNbVWMBSzNzRlrscxPTcuOAE5RrwAtgwoiLNWuRY+o7AsuIg4JSzat2q0ECmwtWM3cjnbuw+0tBUqsV286jH3OJA1vDG7tUA4" +
            "PjmkuEQ4FC35uKu8cqY6t0M5WjfOOGS7LijVuaYyHa/dvBI0yTlisDKol7r0uhU62jVxsIW45risOoq65zQdNoS65TSjOFQ7LrjkMFG9Izrss7UvPDVHuJ8z" +
            "CTN6OI260z2VqWC4zjt/OW25XDV4vFS1ODj8uukc4rQLtmex1zlXtR+4mjY2qNYl97hkupM0zzcTvSU1+7FcKIq24L0NOPo5l60yuPQ4/6xTvLA5frWlMNg0" +
            "Zrv+txm6bTWJNPA2MjFCpXQuuzC3uIy3wbfDNku8DBxZOCu2kDYOtrg6iqyXMRa7P7P5NNYx/jXevea0Zi68Mxs2VjUfuGi1yzlZNEs6RLk1N1WxFS33NDK2" +
            "L7QpKA==";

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
            new[] { 0.0023f, 0.9976f, 0.0001f, 0.0000f, 0.0000f },
            new[] { 0.0000f, 0.0000f, 1.0000f, 0.0000f, 0.0000f },
            new[] { 0.0001f, 0.0000f, 0.0000f, 0.9999f, 0.0000f },
            new[] { 0.0002f, 0.0000f, 0.0000f, 0.0000f, 0.9998f },
        };
    }
}
